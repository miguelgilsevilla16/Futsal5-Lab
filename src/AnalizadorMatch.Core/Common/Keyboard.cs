//
//  Copyright (C) 2014 Andoni Morales Alastruey
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 2 of the License, or
//  (at your option) any later version.
//
//  This program is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY; without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with this program; if not, write to the Free Software
//  Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA 02110-1301, USA.
//
using System;
using System.Collections.Generic;
using AnalizadorMatch.Core.Store;

namespace AnalizadorMatch.Core.Common
{
	/// <summary>
	/// Conversión entre nombres de tecla y códigos.
	/// LongoMatch 1.1.1 guardaba los atajos como «keyvals» de GDK, que son los
	/// keysyms estándar de X11. Esta tabla independiente del toolkit conserva esos
	/// mismos valores para que los atajos de los ficheros existentes sigan siendo válidos.
	/// </summary>
	public class Keyboard
	{
		static readonly Dictionary<string, uint> nameToKeyval;
		static readonly Dictionary<uint, string> keyvalToName;

		static Keyboard ()
		{
			nameToKeyval = new Dictionary<string, uint> (StringComparer.Ordinal);
			keyvalToName = new Dictionary<uint, string> ();

			// ASCII imprimible: el keysym coincide con el código del carácter.
			string[] punct = {
				"space", "exclam", "quotedbl", "numbersign", "dollar", "percent", "ampersand",
				"apostrophe", "parenleft", "parenright", "asterisk", "plus", "comma", "minus",
				"period", "slash"
			};
			for (int i = 0; i < punct.Length; i++)
				Add (punct [i], (uint)(0x20 + i));
			for (uint c = '0'; c <= '9'; c++)
				Add (((char)c).ToString (), c);
			string[] punct2 = { "colon", "semicolon", "less", "equal", "greater", "question", "at" };
			for (int i = 0; i < punct2.Length; i++)
				Add (punct2 [i], (uint)(0x3a + i));
			for (uint c = 'A'; c <= 'Z'; c++)
				Add (((char)c).ToString (), c);
			string[] punct3 = { "bracketleft", "backslash", "bracketright", "asciicircum", "underscore", "grave" };
			for (int i = 0; i < punct3.Length; i++)
				Add (punct3 [i], (uint)(0x5b + i));
			for (uint c = 'a'; c <= 'z'; c++)
				Add (((char)c).ToString (), c);
			Add ("braceleft", 0x7b);
			Add ("bar", 0x7c);
			Add ("braceright", 0x7d);
			Add ("asciitilde", 0x7e);
			// Latin-1 frecuentes en teclados españoles
			Add ("exclamdown", 0xa1);
			Add ("questiondown", 0xbf);
			Add ("ccedilla", 0xe7);
			Add ("Ccedilla", 0xc7);
			Add ("ntilde", 0xf1);
			Add ("Ntilde", 0xd1);
			Add ("masculine", 0xba);
			Add ("ordfeminine", 0xaa);

			// Teclas de función y control
			Add ("BackSpace", 0xff08);
			Add ("Tab", 0xff09);
			Add ("Return", 0xff0d);
			Add ("Pause", 0xff13);
			Add ("Escape", 0xff1b);
			Add ("Home", 0xff50);
			Add ("Left", 0xff51);
			Add ("Up", 0xff52);
			Add ("Right", 0xff53);
			Add ("Down", 0xff54);
			Add ("Page_Up", 0xff55);
			Add ("Page_Down", 0xff56);
			Add ("End", 0xff57);
			Add ("Insert", 0xff63);
			Add ("Delete", 0xffff);
			Add ("KP_Enter", 0xff8d);
			Add ("KP_Multiply", 0xffaa);
			Add ("KP_Add", 0xffab);
			Add ("KP_Subtract", 0xffad);
			Add ("KP_Decimal", 0xffae);
			Add ("KP_Divide", 0xffaf);
			for (uint i = 0; i <= 9; i++)
				Add ("KP_" + i, 0xffb0 + i);
			for (uint i = 1; i <= 12; i++)
				Add ("F" + i, 0xffbe + i - 1);
			Add ("Shift_L", 0xffe1);
			Add ("Shift_R", 0xffe2);
			Add ("Control_L", 0xffe3);
			Add ("Control_R", 0xffe4);
			Add ("Alt_L", 0xffe9);
			Add ("Alt_R", 0xffea);
			Add ("Super_L", 0xffeb);
			Add ("Super_R", 0xffec);
			Add ("ISO_Level3_Shift", 0xfe03);
		}

		static void Add (string name, uint keyval)
		{
			nameToKeyval [name] = keyval;
			if (!keyvalToName.ContainsKey (keyval))
				keyvalToName [keyval] = name;
		}

		/// <summary>Devuelve el keyval del nombre, o 0xffffff (GDK_KEY_VoidSymbol) si no existe.</summary>
		public static uint KeyvalFromName (string name)
		{
			uint val;
			if (name != null && nameToKeyval.TryGetValue (name, out val))
				return val;
			return 0xffffff;
		}

		/// <summary>Nombre del keyval, o null si no se conoce (como gdk_keyval_name).</summary>
		public static string NameFromKeyval (uint keyval)
		{
			string name;
			return keyvalToName.TryGetValue (keyval, out name) ? name : null;
		}

		/// <summary>Pasa a minúsculas las letras ASCII y Latin-1 (como gdk_keyval_to_lower).</summary>
		public static uint ToLower (uint keyval)
		{
			if (keyval >= 'A' && keyval <= 'Z')
				return keyval + 0x20;
			if (keyval >= 0xc0 && keyval <= 0xde && keyval != 0xd7)
				return keyval + 0x20;
			return keyval;
		}

		public static HotKey ParseName (string name)
		{
			int key = 0, modifier = 0, i;

			if (name.Contains (">+")) {
				i = name.IndexOf ('+');
				modifier = (int)KeyvalFromName (name.Substring (1, i - 2));
				key = (int)KeyvalFromName (name.Substring (i + 1));
			} else {
				key = (int)KeyvalFromName (name);
			}
			return new HotKey { Key = key, Modifier = modifier };
		}

		public static string HotKeyName (HotKey hotkey)
		{
			if (hotkey.Modifier != -1 && hotkey.Modifier != 0) {
				return string.Format ("<{0}>+{1}", NameFromKeyval ((uint)hotkey.Modifier),
					NameFromKeyval ((uint)hotkey.Key));
			} else {
				return string.Format ("{0}", NameFromKeyval ((uint)hotkey.Key));
			}
		}
	}
}
