//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Tests.Compat
{
	/// <summary>
	/// Compatibilidad con ficheros reales del Programa A (LongoMatch 1.1.1):
	/// plantillas futsal.lct / FUTSAL.ltt y catálogo es/longomatch.mo.
	/// </summary>
	[TestFixture]
	public class TestProgramACompatibility
	{
		static string Fixture (params string[] parts)
		{
			return Path.Combine (new[] { TestContext.CurrentContext.TestDirectory, "Fixtures" }
				.Concat (parts).ToArray ());
		}

		[Test]
		public void LoadsDashboardFromProgramA ()
		{
			Dashboard d = Serializer.Load<Dashboard> (Fixture ("futsal.lct"));
			Assert.IsNotNull (d);
			Assert.AreEqual (27, d.List.Count, "25 event buttons + 2 tag buttons");
			Assert.AreEqual (25, d.List.OfType<AnalysisEventButton> ().Count ());
			Assert.AreEqual (2, d.List.OfType<TagButton> ().Count ());
			Assert.IsTrue (d.List.OfType<AnalysisEventButton> ()
				.All (b => b.EventType != null && !string.IsNullOrEmpty (b.EventType.Name)));
		}

		[Test]
		public void LoadsTeamFromProgramA ()
		{
			Team t = Serializer.Load<Team> (Fixture ("FUTSAL.ltt"));
			Assert.IsNotNull (t);
			Assert.AreEqual (12, t.List.Count);
			Assert.IsTrue (t.List.All (p => p != null && p.Name != null));
		}

		[Test]
		public void DashboardRoundTripIsStable ()
		{
			Dashboard d = Serializer.Load<Dashboard> (Fixture ("futsal.lct"));
			Utils.CheckSerialization (d);
		}

		[Test]
		public void TeamRoundTripIsStable ()
		{
			Team t = Serializer.Load<Team> (Fixture ("FUTSAL.ltt"));
			Utils.CheckSerialization (t);
		}

		[Test]
		public void SavedFilesKeepOriginalTypeNames ()
		{
			// Los ficheros que escribimos deben poder abrirse con el Programa A.
			Dashboard d = Serializer.Load<Dashboard> (Fixture ("futsal.lct"));
			var ms = new MemoryStream ();
			Serializer.Save (d, ms);
			string json = System.Text.Encoding.UTF8.GetString (ms.ToArray ());
			StringAssert.Contains ("\"AnalizadorMatch.Core.Store.Templates.Dashboard, AnalizadorMatch.Core\"", json);
			StringAssert.Contains ("\"AnalizadorMatch.Core.Store.AnalysisEventButton, AnalizadorMatch.Core\"", json);
		}

		[Test]
		public void SpanishCatalogFromProgramAIsUsed ()
		{
			try {
				Catalog.Init ("longomatch", Fixture ("locale"), new CultureInfo ("es-ES"));
				string translated = Catalog.GetString ("Delete selected event");
				Assert.AreNotEqual ("Delete selected event", translated);
				Assert.IsFalse (string.IsNullOrWhiteSpace (translated));
			} finally {
				Catalog.Reset ();
			}
			Assert.AreEqual ("Delete selected event", Catalog.GetString ("Delete selected event"));
		}
	}

	[TestFixture]
	public class TestSerializerSecurity
	{
		static T LoadString<T> (string json)
		{
			return Serializer.Load<T> (new MemoryStream (System.Text.Encoding.UTF8.GetBytes (json)));
		}

		[Test]
		public void RejectsArbitraryFrameworkTypes ()
		{
			string json = "{ \"$type\": \"System.IO.FileInfo, System.IO.FileSystem\", \"fileName\": \"x\" }";
			var ex = Assert.Throws<JsonSerializationException> (() => LoadString<object> (json));
			StringAssert.Contains ("not allowed", ex.ToString ());
		}

		[Test]
		public void RejectsGadgetNestedInsideAllowedDocument ()
		{
			string json = "{ \"$type\": \"AnalizadorMatch.Core.Store.Templates.Dashboard, AnalizadorMatch.Core\"," +
			              "  \"List\": { \"$type\": \"System.Collections.Generic.List`1[[System.Diagnostics.Process, System.Diagnostics.Process]], System.Private.CoreLib\", \"$values\": [] } }";
			var ex = Assert.Throws<JsonSerializationException> (() => LoadString<Dashboard> (json));
			StringAssert.Contains ("not allowed", ex.ToString ());
		}

		[Test]
		public void BinaryFormatIsRefused ()
		{
			Assert.Throws<NotSupportedException> (() =>
				Serializer.Load<Dashboard> (new MemoryStream (new byte[] { 0, 1, 0, 0 }), SerializationType.Binary));
		}

		[Test]
		public void AllowsApplicationAndCollectionTypes ()
		{
			Assert.IsTrue (SafeTypeBinder.IsAllowed (typeof(Dashboard)));
			Assert.IsTrue (SafeTypeBinder.IsAllowed (typeof(System.Collections.Generic.List<Player>)));
			Assert.IsFalse (SafeTypeBinder.IsAllowed (typeof(System.Diagnostics.Process)));
			Assert.IsFalse (SafeTypeBinder.IsAllowed (typeof(System.Collections.Generic.List<System.IO.FileInfo>)));
		}

		[Test]
		public void RejectsOversizedImages ()
		{
			string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='100000' height='10'><rect width='10' height='10'/></svg>";
			Assert.Throws<FormatException> (() => Image.Deserialize (System.Text.Encoding.UTF8.GetBytes (svg)));
			Assert.Throws<FormatException> (() => Image.Deserialize (new byte[] { 1, 2, 3, 4 }));
		}
	}

	[TestFixture]
	public class TestKeyboardCompatibility
	{
		// Valores de GDK (keysyms de X11) que LongoMatch 1.1.1 guardaba en los ficheros.
		[TestCase ("space", 0x20)]
		[TestCase ("d", 0x64)]
		[TestCase ("plus", 0x2b)]
		[TestCase ("minus", 0x2d)]
		[TestCase ("Left", 0xff51)]
		[TestCase ("Up", 0xff52)]
		[TestCase ("Right", 0xff53)]
		[TestCase ("Down", 0xff54)]
		[TestCase ("Shift_L", 0xffe1)]
		[TestCase ("Control_L", 0xffe3)]
		[TestCase ("Alt_L", 0xffe9)]
		[TestCase ("F1", 0xffbe)]
		[TestCase ("F12", 0xffc9)]
		[TestCase ("KP_5", 0xffb5)]
		public void KeyvalsMatchGdk (string name, int keyval)
		{
			Assert.AreEqual ((uint)keyval, Keyboard.KeyvalFromName (name));
			Assert.AreEqual (name, Keyboard.NameFromKeyval ((uint)keyval));
		}

		[Test]
		public void DefaultHotkeysParseAndPrint ()
		{
			HotKey hk = Keyboard.ParseName ("<Shift_L>+d");
			Assert.AreEqual (0x64, hk.Key);
			Assert.AreEqual (0xffe1, hk.Modifier);
			Assert.AreEqual ("<Shift_L>+d", hk.ToString ());

			Hotkeys all = new Hotkeys ();
			foreach (HotKey k in all.ActionsHotkeys.Values) {
				Assert.AreNotEqual (0xffffff, k.Key, "unknown key name in defaults");
				Assert.IsNotNull (Keyboard.NameFromKeyval ((uint)k.Key));
			}
		}

		[Test]
		public void ToLowerMatchesGdk ()
		{
			Assert.AreEqual ((uint)'a', Keyboard.ToLower ('A'));
			Assert.AreEqual (0xf1u, Keyboard.ToLower (0xd1)); // Ñ -> ñ
			Assert.AreEqual (0xd7u, Keyboard.ToLower (0xd7)); // × no cambia
			Assert.AreEqual (0xff51u, Keyboard.ToLower (0xff51));
		}
	}
}

namespace Tests.Compat
{
	[TestFixture]
	public class TestUpstreamFixes
	{
		[Test]
		public void DashboardTimersReturnsTimerButtonsTimers ()
		{
			// LongoMatch 1.1.1 filtraba List.OfType<Timer>() sobre botones: siempre vacío.
			Dashboard d = Dashboard.DefaultTemplate (1);
			int before = d.Timers.Count;
			TimerButton tb = new TimerButton { Timer = new Timer { Name = "Posesión" } };
			d.List.Add (tb);
			Assert.AreEqual (before + 1, d.Timers.Count);
			Assert.Contains (tb.Timer, d.Timers);
		}
	}
}

namespace Tests.Compat
{
	[TestFixture]
	public class TestColorFormat
	{
		[Test]
		public void RgbStringIsZeroPaddedAndRoundTrips ()
		{
			// LongoMatch 1.1.1 producía "#FF00" para el rojo (sin relleno a dos dígitos).
			var red = new AnalizadorMatch.Core.Common.Color (255, 0, 0);
			Assert.AreEqual ("#FF0000", red.ToRGBString (false));
			Assert.AreEqual ("#FF0000FF", red.ToRGBString (true));
			var c = new AnalizadorMatch.Core.Common.Color (1, 2, 3, 4);
			Assert.AreEqual (c.ToRGBString (true), AnalizadorMatch.Core.Common.Color.Parse (c.ToRGBString (true)).ToRGBString (true));
		}
	}
}
