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
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using AnalizadorMatch.App;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Views;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestExcelAdvanced
	{
		[AvaloniaTest]
		public void CustomCategoriesWeightsAndFormulasAreExported ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-xl-" + Guid.NewGuid ().ToString ("N"));
			try {
				var fake = new FakePlayer ();
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = p, Duration = new Time (2400000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => fake);
				var vm = new MainWindowViewModel (projects, player);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				// Sin crono: los minutos son tiempo corrido del vídeo
				vm.Project.Scoreboard = new ScoreboardInfo { NoClock = true };
				foreach (var x in vm.Project.LocalTeamTemplate.List.Take (5))
					Lineups.Toggle (vm.Project, false, x, 0);

				// Una parte de 0 a 40 min: sin ella no hay minutaje
				var part = vm.Periods.Items [0];
				player.Position = 0; part.Mark.Execute (null);
				player.Position = 2400000; part.Mark.Execute (null);

				// Dos categorías que no son de la plantilla: «Asistencia jugada» y «Robo de balón»
				var players = vm.Project.LocalTeamTemplate.List.OfType<Player> ().ToList ();
				vm.Project.Timeline.Add (new TimelineEvent { EventType = new AnalysisEventType { Name = "Asistencia jugada" },
					Start = new Time (700000), Stop = new Time (710000), EventTime = new Time (700000), Players = new System.Collections.Generic.List<Player> { players [0] } });
				vm.Project.Timeline.Add (new TimelineEvent { EventType = new AnalysisEventType { Name = "Robo de balón" },
					Start = new Time (800000), Stop = new Time (810000), EventTime = new Time (800000), Players = new System.Collections.Generic.List<Player> { players [1] } });
				vm.ShowSectionCommand.Execute (Section.Statistics);
				Dispatcher.UIThread.RunJobs ();
				vm.Statistics.Refresh ();
				Dispatcher.UIThread.RunJobs ();

				var ms = new MemoryStream ();
				vm.Statistics.SaveExcel (ms);
				ms.Position = 0;
				using var wb = new ClosedXML.Excel.XLWorkbook (ms);

				// Jugadores: columnas personalizadas entre Paradas y Balance; pesos editables; fórmulas con $
				var js = wb.Worksheet ("Jugadores");
				var head = Enumerable.Range (1, 30).Select (c => js.Cell (1, c).GetString ()).ToList ();
				int paradas = head.IndexOf ("Paradas") + 1, balance = head.IndexOf ("Balance balón") + 1;
				Assert.That (head.IndexOf ("Asistencia jugada") + 1, Is.EqualTo (paradas + 1), "custom column right after Paradas");
				Assert.That (head.IndexOf ("Robo de balón") + 1, Is.EqualTo (paradas + 2));
				Assert.That (head.IndexOf ("Amarillas") + 1, Is.EqualTo (paradas + 3), "cards follow the custom columns");
				Assert.That (head.IndexOf ("Rojas") + 1, Is.EqualTo (paradas + 4));
				Assert.That (balance, Is.EqualTo (paradas + 5), "Balance follows the card columns");

				int wLab = head.IndexOf ("Val. / 20 min") + 3, wVal = wLab + 1;
				int pesoRow = Enumerable.Range (2, 20).First (r => js.Cell (r, wLab).GetString () == "Asistencia jugada");
				Assert.That (js.Cell (pesoRow, wVal).GetValue<double> (), Is.EqualTo (2));
				int roboRow = Enumerable.Range (2, 20).First (r => js.Cell (r, wLab).GetString () == "Robo de balón");
				Assert.That (js.Cell (roboRow, wVal).GetValue<double> (), Is.EqualTo (1.5));

				int pir = head.IndexOf ("Valoración (PIR)") + 1;
				int totRow = Enumerable.Range (2, 30).First (r => js.Cell (r, 1).GetString () == "Total");
				int pct = head.IndexOf ("Puntería") + 1, v20 = head.IndexOf ("Val. / 20 min") + 1;
				Assert.That (js.Cell (totRow, pct).FormulaA1, Does.Contain ("/SUM("), "puntería de equipo = a puerta / tiros");
				Assert.That (js.Cell (totRow, v20).FormulaA1, Does.Contain ("*1200/"), "val./20 min total");
				Assert.That (js.Cell (2, pir).FormulaA1, Does.Contain ("$"), "PIR references weight cells");
				Assert.That (js.Cell (2, balance).FormulaA1, Does.Match (@"^H\d+-G\d+$").Or.Match (@"^=?[A-Z]+\d+-[A-Z]+\d+$"));

				// Quintetos: índice de dominio y rendimiento como fórmulas
				var qs = wb.Worksheet ("Quintetos");
				var qhead = Enumerable.Range (1, 15).Select (c => qs.Cell (1, c).GetString ()).ToList ();
				Assert.That (qhead, Does.Contain ("Índice de dominio"));
				Assert.That (qs.Cell (2, 14).FormulaA1, Does.Contain ("H2"));
				Assert.That (qs.Cell (2, 15).FormulaA1, Does.StartWith ("IF(D2>=120"));

				// Resumen: lectura rápida con INDEX/MATCH protegidos por IFERROR
				var rs = wb.Worksheet ("Resumen y Equipo");
				int lr = Enumerable.Range (1, 60).First (r => rs.Cell (r, 1).GetString () == "MVP (mayor valoración PIR)");
				Assert.That (rs.Cell (lr, 2).FormulaA1, Does.StartWith ("IFERROR(INDEX("));
				Assert.That (rs.Cell (lr + 1, 2).FormulaA1, Does.StartWith ("IFERROR(INDEX("));
				Assert.That (rs.Cell (lr + 3, 2).FormulaA1, Does.StartWith ("IFERROR(INDEX("));

				// Leyenda: el orden no se reordena solo; se indica cómo hacerlo con el autofiltro
				Assert.That (Enumerable.Range (1, 80).Any (r => js.Cell (r, 1).GetString ().Contains ("autofiltro")), "nota de reordenación en Jugadores");
				Assert.That (Enumerable.Range (1, 40).Any (r => qs.Cell (r, 1).GetString ().Contains ("autofiltro")), "nota de reordenación en Quintetos");

				// Resumen: subtítulo y filas de acciones personalizadas
				int sub = Enumerable.Range (1, 60).First (r => rs.Cell (r, 1).GetString () == "Acciones personalizadas / tácticas");
				Assert.That (rs.Cell (sub + 1, 1).GetString (), Is.EqualTo ("Asistencia jugada"));
			} finally { if (Directory.Exists (dir)) Directory.Delete (dir, true); }
		}
	}
}
