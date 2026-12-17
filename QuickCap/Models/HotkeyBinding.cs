using System;
using System.Collections.Generic;
using System.Windows.Forms;
using QuickCap.Services;

namespace QuickCap.Models;

public sealed class HotkeyBinding : IEquatable<HotkeyBinding>
{
	public uint Modifiers { get; set; }

	public uint Key { get; set; }

	public uint NormalizedModifiers => Modifiers & 0x0Fu;

	public uint NormalizedKeyCode => Key & 0xFFFFu;

	public bool IsUnbound => NormalizedKeyCode == 0;

	public HotkeyBinding()
	{
	}

	public HotkeyBinding(uint modifiers, Keys key)
	{
		Modifiers = modifiers & 0x0Fu;
		Key = (uint)(key & Keys.KeyCode);
	}

	public HotkeyBinding Clone()
	{
		return new HotkeyBinding
		{
			Modifiers = NormalizedModifiers,
			Key = NormalizedKeyCode
		};
	}

	public bool Equals(HotkeyBinding? other)
	{
		if (other == null)
		{
			return false;
		}
		return NormalizedModifiers == other.NormalizedModifiers && NormalizedKeyCode == other.NormalizedKeyCode;
	}

	public override bool Equals(object? obj) => Equals(obj as HotkeyBinding);

	public override int GetHashCode() => HashCode.Combine(NormalizedModifiers, NormalizedKeyCode);

	public string ToDisplayString()
	{
		uint keyCode = NormalizedKeyCode;
		if (keyCode == 0)
		{
			return LocalizationService.T("hotkey.unassigned");
		}
		List<string> list = new List<string>(5);
		uint mods = NormalizedModifiers;
		if ((mods & 2u) != 0)
		{
			list.Add("Ctrl");
		}
		if ((mods & 4u) != 0)
		{
			list.Add("Shift");
		}
		if ((mods & 1u) != 0)
		{
			list.Add("Alt");
		}
		if ((mods & 8u) != 0)
		{
			list.Add("Win");
		}
		list.Add(FormatKeyName((Keys)keyCode));
		return string.Join("+", list);
	}

	public static string FormatKeyName(Keys key)
	{
		Keys code = key & Keys.KeyCode;
		if (code >= Keys.D0 && code <= Keys.D9)
		{
			return ((char)('0' + (code - Keys.D0))).ToString();
		}
		if (code >= Keys.NumPad0 && code <= Keys.NumPad9)
		{
			return $"Num{code - Keys.NumPad0}";
		}
		return code switch
		{
			Keys.Return => "Enter",
			Keys.Back => "Backspace",
			Keys.Escape => "Esc",
			Keys.Space => "Space",
			Keys.Capital => "CapsLock",
			Keys.Next => "PageDown",
			Keys.Prior => "PageUp",
			Keys.Snapshot => "PrintScreen",
			Keys.OemMinus => "-",
			Keys.Oemplus => "+",
			Keys.OemOpenBrackets => "[",
			Keys.OemCloseBrackets => "]",
			Keys.OemPipe => "\\",
			Keys.OemSemicolon => ";",
			Keys.OemQuotes => "'",
			Keys.Oemcomma => ",",
			Keys.OemPeriod => ".",
			Keys.OemQuestion => "/",
			Keys.Oemtilde => "`",
			Keys.Add => "Num+",
			Keys.Subtract => "Num-",
			Keys.Multiply => "Num*",
			Keys.Divide => "Num/",
			Keys.Decimal => "Num.",
			_ => code.ToString(),
		};
	}
}
