using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using QuickCap.Native;

namespace QuickCap.Services;

public sealed class AudioCaptureService : IDisposable
{
	internal sealed class StereoFloatRingBuffer
	{
		private readonly float[] _buffer;

		private readonly object _sync = new object();

		private int _readPos;

		private int _writePos;

		private int _count;

		public StereoFloatRingBuffer(int capacity)
		{
			_buffer = new float[capacity];
		}

		public void Write(float[] data, int length)
		{
			if (length <= 0)
			{
				return;
			}
			lock (_sync)
			{
				int cap = _buffer.Length;
				if (length >= cap)
				{
					Array.Copy(data, length - cap, _buffer, 0, cap);
					_readPos = 0;
					_writePos = 0;
					_count = cap;
					return;
				}
				int first = Math.Min(length, cap - _writePos);
				Array.Copy(data, 0, _buffer, _writePos, first);
				int remaining = length - first;
				if (remaining > 0)
				{
					Array.Copy(data, first, _buffer, 0, remaining);
				}
				_writePos = (_writePos + length) % cap;
				int overflow = _count + length - cap;
				if (overflow > 0)
				{
					_readPos = (_readPos + overflow) % cap;
					_count = cap;
				}
				else
				{
					_count += length;
				}
			}
		}

		public int Read(float[] dest, int requested)
		{
			if (requested <= 0)
			{
				return 0;
			}
			lock (_sync)
			{
				int toRead = Math.Min(requested, _count);
				if (toRead <= 0)
				{
					return 0;
				}
				int cap = _buffer.Length;
				int first = Math.Min(toRead, cap - _readPos);
				Array.Copy(_buffer, _readPos, dest, 0, first);
				int remaining = toRead - first;
				if (remaining > 0)
				{
					Array.Copy(_buffer, 0, dest, first, remaining);
				}
				_readPos = (_readPos + toRead) % cap;
				_count -= toRead;
				return toRead;
			}
		}

		public void TrimToMax(int maxCount)
		{
			lock (_sync)
			{
				if (_count > maxCount)
				{
					int drop = (_count - maxCount) & ~1;
					_readPos = (_readPos + drop) % _buffer.Length;
					_count -= drop;
				}
			}
		}

		public void Clear()
		{
			lock (_sync)
			{
				_readPos = 0;
				_writePos = 0;
				_count = 0;
			}
		}
	}

	private sealed class ResampleState
	{
		public float PrevLeft;

		public float PrevRight;

		public double Phase;

		public bool Initialized;
	}

	private static readonly Guid IeeeFloatSubFormat = new Guid("00000003-0000-0010-8000-00aa00389b71");

	public const int TargetSampleRate = 48000;

	public const int TargetChannels = 2;

	private const int ChunkDurationMs = 20;

	private const int FramesPerChunk = 960;

	private const int SamplesPerChunk = 1920;

	private const int BytesPerChunk = 3840;

	private readonly string _mixPipeName;

	private readonly string? _sysPipeName;

	private readonly string? _micPipeName;

	private readonly StereoFloatRingBuffer? _systemBuffer;

	private readonly StereoFloatRingBuffer? _micBuffer;

	private readonly ResampleState _systemResample = new ResampleState();

	private readonly ResampleState _micResample = new ResampleState();

	private readonly float _systemGain;

	private readonly float _micGain;

	private readonly bool _enableNoiseGate;

	private readonly float _gateOpenThreshold;

	private readonly float _gateCloseThreshold;

	private MMDevice? _systemDevice;

	private MMDevice? _micDevice;

	private WasapiLoopbackCapture? _loopbackCapture;

	private WasapiCapture? _micCapture;

	private NamedPipeServerStream? _mixPipe;

	private NamedPipeServerStream? _sysPipe;

	private NamedPipeServerStream? _micPipe;

	private CancellationTokenSource? _cts;

	private Thread? _writerThread;

	private volatile bool _isMicMuted;

	private volatile bool _disposed;

	public string FfmpegPipePath => "\\\\.\\pipe\\" + _mixPipeName;

	public string? SystemTrackPipePath
	{
		get
		{
			if (_sysPipeName == null)
			{
				return null;
			}
			return "\\\\.\\pipe\\" + _sysPipeName;
		}
	}

	public string? MicTrackPipePath
	{
		get
		{
			if (_micPipeName == null)
			{
				return null;
			}
			return "\\\\.\\pipe\\" + _micPipeName;
		}
	}

	public bool HasActiveSources { get; }

	public bool IsMultiTrackActive { get; }

	public bool IsMicMuted
	{
		get
		{
			return _isMicMuted;
		}
		set
		{
			_isMicMuted = value;
		}
	}

	public AudioCaptureService(bool captureSystemAudio, bool captureMicrophone, string? systemDeviceId = null, string? micDeviceId = null, bool initialMicMuted = false, int systemGainPercent = 100, int micGainPercent = 100, bool enableNoiseGate = false, int noiseGateThresholdDb = -42, bool enableMultiTrack = false)
	{
		string text = Guid.NewGuid().ToString("N");
		_mixPipeName = "quickcap_audio_" + text;
		_isMicMuted = initialMicMuted;
		_systemGain = (float)Math.Clamp(systemGainPercent, 0, 200) / 100f;
		_micGain = (float)Math.Clamp(micGainPercent, 0, 200) / 100f;
		_enableNoiseGate = enableNoiseGate;
		_gateOpenThreshold = (float)Math.Pow(10.0, (double)Math.Clamp(noiseGateThresholdDb, -60, -15) / 20.0);
		_gateCloseThreshold = _gateOpenThreshold * 0.65f;
		if (captureSystemAudio)
		{
			MMDevice? mMDevice = ResolveDevice(DataFlow.Render, systemDeviceId);
			if (mMDevice != null)
			{
				try
				{
					_systemDevice = mMDevice;
					_systemBuffer = new StereoFloatRingBuffer(96000);
					_loopbackCapture = new WasapiLoopbackCapture(mMDevice);
					_loopbackCapture.DataAvailable += OnSystemDataAvailable;
					_loopbackCapture.RecordingStopped += OnSystemRecordingStopped;
				}
				catch (Exception ex)
				{
					AppLogger.Error("AudioCaptureService system loopback init failed", ex);
					_loopbackCapture?.Dispose();
					_loopbackCapture = null;
					_systemDevice?.Dispose();
					_systemDevice = null;
					_systemBuffer = null;
				}
			}
		}
		if (captureMicrophone)
		{
			MMDevice? mMDevice2 = ResolveDevice(DataFlow.Capture, micDeviceId);
			if (mMDevice2 != null)
			{
				try
				{
					_micDevice = mMDevice2;
					_micBuffer = new StereoFloatRingBuffer(96000);
					_micCapture = new WasapiCapture(mMDevice2);
					_micCapture.DataAvailable += OnMicDataAvailable;
					_micCapture.RecordingStopped += OnMicRecordingStopped;
				}
				catch (Exception ex)
				{
					AppLogger.Error("AudioCaptureService mic init failed", ex);
					_micCapture?.Dispose();
					_micCapture = null;
					_micDevice?.Dispose();
					_micDevice = null;
					_micBuffer = null;
				}
			}
		}
		HasActiveSources = _loopbackCapture != null || _micCapture != null;
		IsMultiTrackActive = enableMultiTrack && _loopbackCapture != null && _micCapture != null;
		if (IsMultiTrackActive)
		{
			_sysPipeName = "quickcap_sys_" + text;
			_micPipeName = "quickcap_mic_" + text;
		}
	}

	public static List<AudioDeviceOption> GetPlaybackDevices()
	{
		return EnumerateDevices(DataFlow.Render);
	}

	public static List<AudioDeviceOption> GetCaptureDevices()
	{
		return EnumerateDevices(DataFlow.Capture);
	}

	private static List<AudioDeviceOption> EnumerateDevices(DataFlow flow)
	{
		List<AudioDeviceOption> list = new List<AudioDeviceOption>
		{
			new AudioDeviceOption(string.Empty, "Varsayılan Cihaz")
		};
		try
		{
			using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
			foreach (MMDevice item in mMDeviceEnumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
			{
				list.Add(new AudioDeviceOption(item.ID, item.FriendlyName));
				item.Dispose();
			}
		}
		catch
		{
		}
		return list;
	}

	private static MMDevice? ResolveDevice(DataFlow flow, string? deviceId)
	{
		try
		{
			using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
			if (!string.IsNullOrWhiteSpace(deviceId))
			{
				try
				{
					MMDevice device = mMDeviceEnumerator.GetDevice(deviceId);
					if (device.State == DeviceState.Active)
					{
						return device;
					}
					device.Dispose();
				}
				catch
				{
				}
			}
			return mMDeviceEnumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia);
		}
		catch
		{
			return null;
		}
	}

	public void Start()
	{
		if (HasActiveSources && !_disposed)
		{
			_cts = new CancellationTokenSource();
			_mixPipe = CreateAudioPipe(_mixPipeName);
			if (IsMultiTrackActive && _sysPipeName != null && _micPipeName != null)
			{
				_sysPipe = CreateAudioPipe(_sysPipeName);
				_micPipe = CreateAudioPipe(_micPipeName);
			}
			bool anyStarted = false;
			if (_loopbackCapture != null)
			{
				try
				{
					_loopbackCapture.StartRecording();
					anyStarted = true;
				}
				catch (Exception ex)
				{
					AppLogger.Error("AudioCaptureService failed to start system loopback", ex);
				}
			}
			if (_micCapture != null)
			{
				try
				{
					_micCapture.StartRecording();
					anyStarted = true;
				}
				catch (Exception ex)
				{
					AppLogger.Error("AudioCaptureService failed to start microphone capture", ex);
				}
			}
			if (!anyStarted)
			{
				AppLogger.Error("AudioCaptureService: no audio device started; audio pipes will emit silence.");
			}
			CancellationToken ct = _cts.Token;
			_writerThread = new Thread(() =>
			{
				PumpAudioLoop(ct);
			})
			{
				IsBackground = true,
				Name = "QuickCapAudioPacer",
				Priority = ThreadPriority.AboveNormal
			};
			_writerThread.Start();
		}
	}

	private static NamedPipeServerStream CreateAudioPipe(string name)
	{
		return new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 122880);
	}

	private void OnSystemRecordingStopped(object? sender, StoppedEventArgs e)
	{
		if (e.Exception != null && !_disposed)
		{
			AppLogger.Error("AudioCaptureService system loopback stopped unexpectedly", e.Exception);
			_systemBuffer?.Clear();
		}
	}

	private void OnMicRecordingStopped(object? sender, StoppedEventArgs e)
	{
		if (e.Exception != null && !_disposed)
		{
			AppLogger.Error("AudioCaptureService microphone stopped unexpectedly", e.Exception);
			_micBuffer?.Clear();
		}
	}

	private void OnSystemDataAvailable(object? sender, WaveInEventArgs e)
	{
		if (_loopbackCapture != null && _systemBuffer != null && e.BytesRecorded > 0)
		{
			WriteNormalizedStereo(e.Buffer, e.BytesRecorded, _loopbackCapture.WaveFormat, _systemBuffer, _systemResample);
		}
	}

	private void OnMicDataAvailable(object? sender, WaveInEventArgs e)
	{
		if (_micCapture != null && _micBuffer != null && e.BytesRecorded > 0)
		{
			WriteNormalizedStereo(e.Buffer, e.BytesRecorded, _micCapture.WaveFormat, _micBuffer, _micResample);
		}
	}

	private static void WriteNormalizedStereo(byte[] buffer, int bytesRecorded, WaveFormat fmt, StereoFloatRingBuffer target, ResampleState resampleState)
	{
		int channels = Math.Max(1, fmt.Channels);
		int bytesPerSample = fmt.BitsPerSample / 8;
		if (bytesPerSample <= 0)
		{
			return;
		}
		int blockAlign = channels * bytesPerSample;
		int frameCount = bytesRecorded / blockAlign;
		if (frameCount <= 0)
		{
			return;
		}
		bool isIeeeFloat = IsIeeeFloatFormat(fmt);
		int stereoSampleCount = frameCount * 2;
		float[] rented = ArrayPool<float>.Shared.Rent(stereoSampleCount);
		try
		{
			for (int i = 0; i < frameCount; i++)
			{
				int offset = i * blockAlign;
				float left = ReadSample(buffer, offset, fmt, isIeeeFloat);
				float right = ((channels >= 2) ? ReadSample(buffer, offset + bytesPerSample, fmt, isIeeeFloat) : left);
				if (channels >= 3)
				{
					if (channels >= 5)
					{
						float center = ReadSample(buffer, offset + 2 * bytesPerSample, fmt, isIeeeFloat) * 0.707f;
						left += center;
						right += center;
					}
					if (channels >= 6)
					{
						left += ReadSample(buffer, offset + 4 * bytesPerSample, fmt, isIeeeFloat) * 0.5f;
						right += ReadSample(buffer, offset + 5 * bytesPerSample, fmt, isIeeeFloat) * 0.5f;
					}
					if (channels >= 8)
					{
						left += ReadSample(buffer, offset + 6 * bytesPerSample, fmt, isIeeeFloat) * 0.5f;
						right += ReadSample(buffer, offset + 7 * bytesPerSample, fmt, isIeeeFloat) * 0.5f;
					}
					left = Math.Clamp(left, -1f, 1f);
					right = Math.Clamp(right, -1f, 1f);
				}
				rented[i * 2] = left;
				rented[i * 2 + 1] = right;
			}
			if (fmt.SampleRate == TargetSampleRate)
			{
				target.Write(rented, stereoSampleCount);
				return;
			}
			double step = (double)fmt.SampleRate / (double)TargetSampleRate;
			if (!resampleState.Initialized)
			{
				resampleState.PrevLeft = rented[0];
				resampleState.PrevRight = rented[1];
				resampleState.Phase = 0.0;
				resampleState.Initialized = true;
			}
			int maxOutFrames = Math.Max(1, (int)Math.Ceiling((double)frameCount / step) + 2);
			float[] outBuf = ArrayPool<float>.Shared.Rent(maxOutFrames * 2);
			try
			{
				int outCount = 0;
				double pos = resampleState.Phase;
				while (pos < (double)(frameCount - 1) && outCount < maxOutFrames)
				{
					float outL;
					float outR;
					if (pos < 0.0)
					{
						float frac = (float)(pos + 1.0);
						outL = resampleState.PrevLeft + (rented[0] - resampleState.PrevLeft) * frac;
						outR = resampleState.PrevRight + (rented[1] - resampleState.PrevRight) * frac;
					}
					else
					{
						int idx0 = (int)pos;
						int idx1 = Math.Min(idx0 + 1, frameCount - 1);
						float frac = (float)(pos - (double)idx0);
						outL = rented[idx0 * 2] + (rented[idx1 * 2] - rented[idx0 * 2]) * frac;
						outR = rented[idx0 * 2 + 1] + (rented[idx1 * 2 + 1] - rented[idx0 * 2 + 1]) * frac;
					}
					outBuf[outCount * 2] = outL;
					outBuf[outCount * 2 + 1] = outR;
					outCount++;
					pos += step;
				}
				resampleState.PrevLeft = rented[(frameCount - 1) * 2];
				resampleState.PrevRight = rented[(frameCount - 1) * 2 + 1];
				resampleState.Phase = pos - (double)frameCount;
				if (outCount > 0)
				{
					target.Write(outBuf, outCount * 2);
				}
			}
			finally
			{
				ArrayPool<float>.Shared.Return(outBuf);
			}
		}
		finally
		{
			ArrayPool<float>.Shared.Return(rented);
		}
	}

	private static bool IsIeeeFloatFormat(WaveFormat fmt)
	{
		if (fmt.Encoding == WaveFormatEncoding.IeeeFloat)
		{
			return true;
		}
		if (fmt is WaveFormatExtensible wfe && wfe.SubFormat == IeeeFloatSubFormat)
		{
			return true;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static float ReadSample(byte[] buffer, int offset, WaveFormat fmt, bool isIeeeFloat)
	{
		ReadOnlySpan<byte> span = buffer.AsSpan(offset);
		if (isIeeeFloat && fmt.BitsPerSample == 32)
		{
			return BinaryPrimitives.ReadSingleLittleEndian(span);
		}
		if (fmt.BitsPerSample == 16)
		{
			return (float)BinaryPrimitives.ReadInt16LittleEndian(span) / 32768f;
		}
		if (fmt.BitsPerSample == 24)
		{
			return (float)(span[0] | (span[1] << 8) | ((sbyte)span[2] << 16)) / 8388608f;
		}
		if (fmt.BitsPerSample == 32)
		{
			return (float)BinaryPrimitives.ReadInt32LittleEndian(span) / 2147483648f;
		}
		return 0f;
	}

	private void PumpAudioLoop(CancellationToken ct)
	{
		NamedPipeServerStream? mixPipe = _mixPipe;
		NamedPipeServerStream? sysPipe = _sysPipe;
		NamedPipeServerStream? micPipe = _micPipe;
		if (mixPipe == null)
		{
			return;
		}
		Win32.timeBeginPeriod(4u);
		try
		{
			using (CancellationTokenSource cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(ct))
			{
				cancellationTokenSource.CancelAfter(TimeSpan.FromSeconds(15.0));
				List<Task> list = new List<Task> { mixPipe.WaitForConnectionAsync(cancellationTokenSource.Token) };
				if (sysPipe != null)
				{
					list.Add(sysPipe.WaitForConnectionAsync(cancellationTokenSource.Token));
				}
				if (micPipe != null)
				{
					list.Add(micPipe.WaitForConnectionAsync(cancellationTokenSource.Token));
				}
				Task.WhenAll(list).GetAwaiter().GetResult();
			}
			_systemBuffer?.Clear();
			_micBuffer?.Clear();
			float[] array = new float[SamplesPerChunk];
			float[] array2 = new float[SamplesPerChunk];
			byte[] array3 = new byte[BytesPerChunk];
			byte[]? array4 = (IsMultiTrackActive ? new byte[BytesPerChunk] : null);
			byte[]? array5 = (IsMultiTrackActive ? new byte[BytesPerChunk] : null);
			bool flag = false;
			float num = 0f;
			int num2 = 0;
			double num3 = (double)Stopwatch.Frequency * ((double)ChunkDurationMs / 1000.0);
			long timestamp = Stopwatch.GetTimestamp();
			long num4 = 0L;
			while (!ct.IsCancellationRequested && mixPipe.IsConnected)
			{
				long num5 = timestamp + (long)((double)(num4 + 1) * num3);
				long timestamp2 = Stopwatch.GetTimestamp();
				if (timestamp2 < num5)
				{
					double remainingMs = (double)(num5 - timestamp2) * 1000.0 / (double)Stopwatch.Frequency;
					int sleepMs = Math.Max(1, (int)Math.Floor(remainingMs));
					if (ct.WaitHandle.WaitOne(sleepMs))
					{
						break;
					}
					continue;
				}
				int num7 = 6;
				while (num7-- > 0 && !ct.IsCancellationRequested && mixPipe.IsConnected && Stopwatch.GetTimestamp() >= timestamp + (long)((double)(num4 + 1) * num3))
				{
					bool hasSystem = _systemBuffer != null;
					bool hasMic = _micBuffer != null;
					bool micMuted = _isMicMuted;
					bool needMic = hasMic && (!micMuted || IsMultiTrackActive);
					if (hasSystem)
					{
						_systemBuffer!.TrimToMax(19200);
						int sysRead = _systemBuffer.Read(array, SamplesPerChunk);
						if (sysRead < SamplesPerChunk)
						{
							Array.Clear(array, sysRead, SamplesPerChunk - sysRead);
							FadeTail(array, sysRead);
						}
					}
					if (needMic)
					{
						_micBuffer!.TrimToMax(19200);
						int micRead = _micBuffer.Read(array2, SamplesPerChunk);
						if (micRead < SamplesPerChunk)
						{
							Array.Clear(array2, micRead, SamplesPerChunk - micRead);
							FadeTail(array2, micRead);
						}
					}
					else if (hasMic)
					{
						_micBuffer!.Clear();
					}
					float num8 = (micMuted ? 0f : _micGain);
					if (needMic && _enableNoiseGate && num8 > 0f)
					{
						double num9 = 0.0;
						for (int i = 0; i < SamplesPerChunk; i++)
						{
							num9 += (double)(array2[i] * array2[i]);
						}
						float num10 = (float)Math.Sqrt(num9 / (double)SamplesPerChunk);
						if (num10 >= _gateOpenThreshold)
						{
							flag = true;
							num2 = 7;
						}
						else if (num10 < _gateCloseThreshold)
						{
							if (num2 > 0)
							{
								num2--;
							}
							else
							{
								flag = false;
							}
						}
						float num11 = (flag ? 1f : 0f);
						num += (num11 - num) * (flag ? 0.65f : 0.25f);
						num8 *= num;
					}
					Span<short> mixSpan = MemoryMarshal.Cast<byte, short>(array3.AsSpan());
					Span<short> sysSpan = (array4 != null) ? MemoryMarshal.Cast<byte, short>(array4.AsSpan()) : Span<short>.Empty;
					Span<short> micSpan = (array5 != null) ? MemoryMarshal.Cast<byte, short>(array5.AsSpan()) : Span<short>.Empty;
					if (hasSystem && needMic && num8 > 0f)
					{
						for (int j = 0; j < SamplesPerChunk; j++)
						{
							float sysSample = Math.Clamp(array[j] * _systemGain, -1f, 1f);
							float micSample = Math.Clamp(array2[j] * num8, -1f, 1f);
							float mixSample = Math.Clamp(sysSample + micSample, -1f, 1f);
							mixSpan[j] = (short)(mixSample * 32767f);
							if (!sysSpan.IsEmpty) sysSpan[j] = (short)(sysSample * 32767f);
							if (!micSpan.IsEmpty) micSpan[j] = (short)(micSample * 32767f);
						}
					}
					else if (hasSystem)
					{
						for (int j = 0; j < SamplesPerChunk; j++)
						{
							float sysSample = Math.Clamp(array[j] * _systemGain, -1f, 1f);
							short s16 = (short)(sysSample * 32767f);
							mixSpan[j] = s16;
							if (!sysSpan.IsEmpty) sysSpan[j] = s16;
							if (!micSpan.IsEmpty) micSpan[j] = 0;
						}
					}
					else if (needMic && num8 > 0f)
					{
						for (int j = 0; j < SamplesPerChunk; j++)
						{
							float micSample = Math.Clamp(array2[j] * num8, -1f, 1f);
							short s16 = (short)(micSample * 32767f);
							mixSpan[j] = s16;
							if (!sysSpan.IsEmpty) sysSpan[j] = 0;
							if (!micSpan.IsEmpty) micSpan[j] = s16;
						}
					}
					else
					{
						Array.Clear(array3, 0, BytesPerChunk);
						if (array4 != null) Array.Clear(array4, 0, BytesPerChunk);
						if (array5 != null) Array.Clear(array5, 0, BytesPerChunk);
					}
					mixPipe.Write(array3, 0, BytesPerChunk);
					if (sysPipe != null && array4 != null && sysPipe.IsConnected)
					{
						sysPipe.Write(array4, 0, BytesPerChunk);
					}
					if (micPipe != null && array5 != null && micPipe.IsConnected)
					{
						micPipe.Write(array5, 0, BytesPerChunk);
					}
					num4++;
				}
			}
		}
		catch (OperationCanceledException)
		{
		}
		catch (IOException)
		{
		}
		catch (ObjectDisposedException)
		{
		}
		catch
		{
		}
		finally
		{
			Win32.timeEndPeriod(4u);
		}
	}

	private static void FadeTail(float[] buf, int validSamples)
	{
		if (validSamples <= 1)
		{
			return;
		}
		int fadeFrames = Math.Min(16, validSamples / 2);
		int startFrame = validSamples / 2 - fadeFrames;
		for (int i = 0; i < fadeFrames; i++)
		{
			float gain = 1f - (float)(i + 1) / (float)fadeFrames;
			int idx = (startFrame + i) * 2;
			buf[idx] *= gain;
			buf[idx + 1] *= gain;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void WriteS16(byte[] buf, int sampleIndex, float value)
	{
		short num = (short)(value * 32767f);
		BinaryPrimitives.WriteInt16LittleEndian(buf.AsSpan(sampleIndex * 2), num);
	}

	public Task StopAsync()
	{
		if (_disposed)
		{
			return Task.CompletedTask;
		}
		try
		{
			_cts?.Cancel();
		}
		catch
		{
		}
		try
		{
			_loopbackCapture?.StopRecording();
		}
		catch
		{
		}
		try
		{
			_micCapture?.StopRecording();
		}
		catch
		{
		}
		DisposePipes();
		if (_writerThread != null && _writerThread.IsAlive)
		{
			_writerThread.Join(TimeSpan.FromSeconds(2.0));
			_writerThread = null;
		}
		return Task.CompletedTask;
	}

	private void DisposePipes()
	{
		try
		{
			_mixPipe?.Dispose();
		}
		catch
		{
		}
		try
		{
			_sysPipe?.Dispose();
		}
		catch
		{
		}
		try
		{
			_micPipe?.Dispose();
		}
		catch
		{
		}
		_mixPipe = null;
		_sysPipe = null;
		_micPipe = null;
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			try
			{
				_cts?.Cancel();
			}
			catch
			{
			}
			try
			{
				_loopbackCapture?.StopRecording();
			}
			catch
			{
			}
			try
			{
				_micCapture?.StopRecording();
			}
			catch
			{
			}
			if (_loopbackCapture != null)
			{
				_loopbackCapture.DataAvailable -= OnSystemDataAvailable;
				_loopbackCapture.RecordingStopped -= OnSystemRecordingStopped;
				_loopbackCapture.Dispose();
				_loopbackCapture = null;
			}
			_systemDevice?.Dispose();
			_systemDevice = null;
			if (_micCapture != null)
			{
				_micCapture.DataAvailable -= OnMicDataAvailable;
				_micCapture.RecordingStopped -= OnMicRecordingStopped;
				_micCapture.Dispose();
				_micCapture = null;
			}
			_micDevice?.Dispose();
			_micDevice = null;
			DisposePipes();
			if (_writerThread != null && _writerThread.IsAlive)
			{
				_writerThread.Join(TimeSpan.FromSeconds(1.0));
				_writerThread = null;
			}
			_cts?.Dispose();
			_cts = null;
		}
	}
}
