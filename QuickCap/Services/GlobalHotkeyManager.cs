using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Native;

namespace QuickCap.Services;

public sealed class GlobalHotkeyManager : NativeWindow, IDisposable
{
	public readonly record struct HotkeyRegistrationFailure(HotkeyAction Action, HotkeyBinding Binding, int Win32Error, bool IsDuplicate);

	private readonly List<int> _registeredIds = new List<int>();

	private readonly List<HotkeyRegistrationFailure> _lastFailures = new List<HotkeyRegistrationFailure>();

	private bool _disposed;

	public IReadOnlyList<HotkeyRegistrationFailure> LastRegistrationFailures => _lastFailures;

	public event Action<HotkeyAction>? HotkeyPressed;

	public GlobalHotkeyManager()
	{
		CreateHandle(new CreateParams
		{
			Caption = "QuickCapHotkeySink",
			Style = 0
		});
	}

	public List<HotkeyAction> RegisterAll(Dictionary<HotkeyAction, HotkeyBinding>? bindings)
	{
		UnregisterAll();
		_lastFailures.Clear();
		List<HotkeyAction> failedActions = new List<HotkeyAction>();
		if (_disposed || Handle == IntPtr.Zero || bindings == null)
		{
			return failedActions;
		}
		HashSet<(uint Modifiers, uint Key)> seenBindings = new HashSet<(uint, uint)>();
		foreach (KeyValuePair<HotkeyAction, HotkeyBinding> entry in bindings)
		{
			HotkeyAction action = entry.Key;
			HotkeyBinding? binding = entry.Value;
			if (!Enum.IsDefined(typeof(HotkeyAction), action) || binding == null)
			{
				continue;
			}
			uint vk = binding.NormalizedKeyCode;
			if (vk == 0)
			{
				continue;
			}
			uint mods = binding.NormalizedModifiers;
			if (!seenBindings.Add((mods, vk)))
			{
				failedActions.Add(action);
				_lastFailures.Add(new HotkeyRegistrationFailure(action, binding.Clone(), 1409, IsDuplicate: true));
				AppLogger.Warn($"Duplicate hotkey binding skipped for {action}: {binding.ToDisplayString()}");
				continue;
			}
			int id = (int)action;
			uint fsModifiers = mods | Win32.MOD_NOREPEAT;
			if (Win32.RegisterHotKey(Handle, id, fsModifiers, vk))
			{
				_registeredIds.Add(id);
			}
			else
			{
				int win32Error = Marshal.GetLastWin32Error();
				failedActions.Add(action);
				_lastFailures.Add(new HotkeyRegistrationFailure(action, binding.Clone(), win32Error, IsDuplicate: false));
				AppLogger.Error($"RegisterHotKey failed for {action} ({binding.ToDisplayString()}): Win32Error={win32Error}");
			}
		}
		return failedActions;
	}

	public void UnregisterAll()
	{
		if (Handle == IntPtr.Zero)
		{
			_registeredIds.Clear();
			return;
		}
		foreach (int registeredId in _registeredIds)
		{
			Win32.UnregisterHotKey(Handle, registeredId);
		}
		_registeredIds.Clear();
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == Win32.WM_HOTKEY)
		{
			int num = ((IntPtr)m.WParam).ToInt32();
			if (Enum.IsDefined(typeof(HotkeyAction), num))
			{
				HotkeyPressed?.Invoke((HotkeyAction)num);
			}
		}
		else
		{
			base.WndProc(ref m);
		}
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			UnregisterAll();
			if (Handle != IntPtr.Zero)
			{
				DestroyHandle();
			}
		}
	}
}
