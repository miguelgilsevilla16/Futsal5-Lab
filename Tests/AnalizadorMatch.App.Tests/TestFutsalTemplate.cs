//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using System.Linq;
using AnalizadorMatch.App;
using AnalizadorMatch.App.Templates;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestFutsalTemplate
	{
		[Test]
		public void DurationsMatchUserTemplateAndShortcutsAreUnique ()
		{
			var d = FutsalTemplate.Create ();
			var buttons = d.List.OfType<AnalysisEventButton> ().ToList ();
			Assert.That (buttons.Select (b => b.Name).Distinct ().Count (), Is.EqualTo (buttons.Count));
			Assert.That (buttons.Select (b => b.HotKey.Key + "/" + b.HotKey.Modifier).Distinct ().Count (), Is.EqualTo (buttons.Count), "unique shortcuts");
			Assert.That (buttons.All (b => b.HotKey.Key != 0xffffff));

			// Misma duración que la plantilla futsal.lct del usuario (Programa A)
			(string, int, int)[] expected = { ("Salida de presión", 10, 0), ("Ataque posicional corto", 12, 0), ("Ataque posicional largo", 20, 0),
				("Defensa alta", 14, 0), ("5x4 largo", 20, 0), ("4x5 corto", 14, 0), ("10 metros", 2, 5), ("Penalti", 2, 5), ("Córner", 8, 0) };
			foreach (var (name, before, after) in expected) {
				var b = buttons.Single (x => x.Name == name);
				Assert.That (b.Start.TotalSeconds, Is.EqualTo (before), name);
				Assert.That (b.Stop.TotalSeconds, Is.EqualTo (after), name);
			}
			Assert.That (buttons.Select (b => b.Name), Does.Contain ("Banda corta").And.Contain ("Banda media").And.Contain ("Banda larga").And.Contain ("Saque de meta"));
			// Se guarda y se vuelve a cargar igual (formato de ficheros compatible con el Programa A)
			var ms = new MemoryStream ();
			Serializer.Save (d, ms);
			ms.Position = 0;
			var back = Serializer.Load<AnalizadorMatch.Core.Store.Templates.Dashboard> (ms);
			Assert.That (back.List.OfType<AnalysisEventButton> ().Select (b => b.Name + b.Start.MSeconds + b.EventType.Color.ToRGBString (false)),
				Is.EqualTo (buttons.Select (b => b.Name + b.Start.MSeconds + b.EventType.Color.ToRGBString (false))));
		}

		[Test]
		public void IsOfferedByDefaultForNewProjects ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-fs-" + Guid.NewGuid ().ToString ("N"));
			try {
				var vm = new ProjectsViewModel (new AppServices (dir), p => null);
				Assert.That (vm.DashboardNames, Does.Contain (FutsalTemplate.NAME));
				Assert.That (vm.Dashboard, Is.EqualTo (FutsalTemplate.NAME));
			} finally {
				Directory.Delete (dir, true);
			}
		}
	}
}
