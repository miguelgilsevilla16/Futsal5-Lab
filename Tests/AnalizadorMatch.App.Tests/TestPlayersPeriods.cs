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
	public class TestPlayersPeriods
	{
		[AvaloniaTest]
		public void PlayersAndPeriodsAreTaggedAndCounted ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-pp-" + Guid.NewGuid ().ToString ("N"));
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

				// Quinteto inicial 1-5 en pista desde el saque (los jugadores se asignan solo entre los que están en pista)
				foreach (var x in vm.Project.LocalTeamTemplate.List.Take (5))
					Lineups.Toggle (vm.Project, false, x, 0);

				// Partes: 0–20 min y 21–40 min
				var p1 = vm.Periods.Items [0];
				var p2 = vm.Periods.Items [1];
				player.Position = 0; p1.Mark.Execute (null);
				player.Position = 1200000; p1.Mark.Execute (null);
				player.Position = 1260000; p2.Mark.Execute (null);
				player.Position = 2400000; p2.Mark.Execute (null);
				Assert.That (p1.Label, Does.StartWith ("1ª parte"));
				Assert.That (vm.Project.Periods.Count, Is.EqualTo (2));

				// Jugadores: sin evento no hace nada; tras etiquetar se asignan al último
				Assert.That (vm.Players.EventHeading, Does.StartWith ("Etiquete"));
				var tiro = vm.Tagging.Buttons.First (b => b.Name == "Tiro a puerta");
				var falta = vm.Tagging.Buttons.First (b => b.Name == "Falta cometida");
				player.Position = 600000;
				tiro.Tag.Execute (tiro);
				var ten = vm.Players.EventChips.First ();
				vm.Players.ToggleEventCommand.Execute (ten);
				Assert.That (ten.IsOn);
				Assert.That (vm.Timeline.Tracks [0].Labels.Values.Any (l => l.Name.EndsWith (" · " + ten.Player.Number)), "dorsal on the timeline");
				player.Position = 1500000;
				falta.Tag.Execute (falta);
				vm.Players.ToggleEventCommand.Execute (vm.Players.EventChips.First ());
				player.Position = 1600000;
				falta.Tag.Execute (falta);
				// Quitar y volver a poner en el evento seleccionado
				vm.Timeline.Selected = vm.Project.Timeline.Last ();
				vm.Players.ToggleEventCommand.Execute (vm.Players.EventChips [1]);

				vm.ShowSectionCommand.Execute (Section.Statistics);
				Dispatcher.UIThread.RunJobs ();
				var st = vm.Statistics;
				Assert.That (st.PeriodRows.Select (r => r.Name + ":" + r.Events + "/" + r.FoulsCommitted), Is.EqualTo (new[] { "1ª parte:1/0", "2ª parte:2/2" }));
				var r0 = st.PlayerRows.First (r => r.Label.StartsWith (ten.Player.Number + " "));
				Assert.That (r0.Events, Is.EqualTo (2));
				Assert.That (r0.OnTarget, Is.EqualTo (1));
				Assert.That (r0.FoulsCommitted, Is.EqualTo (1));
				Assert.That (st.PlayerRows.Count, Is.EqualTo (2));

				// Excel: seis pestañas fijas; Equipo va dentro de «Resumen y Equipo» junto a categorías y partes
				var ms = new MemoryStream ();
				st.SaveExcel (ms);
				ms.Position = 0;
				using (var wb = new ClosedXML.Excel.XLWorkbook (ms)) {
					Assert.That (wb.Worksheets.Select (x => x.Name), Is.EqualTo (new[] { "Resumen y Equipo", "Jugadores", "Quintetos", "Minutos", "Línea Temporal", "Mapas de Calor" }));
					var rs = wb.Worksheet ("Resumen y Equipo");
					int hr = Enumerable.Range (1, 40).First (r => rs.Cell (r, 1).GetString () == "Concepto");
					Assert.That (rs.Cell (hr + 3, 1).GetString (), Is.EqualTo ("Tiros a puerta"));
					Assert.That (rs.Cell (hr + 3, 2).GetValue<int> (), Is.EqualTo (st.Rows.FirstOrDefault (r => r.Name == "Tiro a puerta")?.Count ?? 0), "tiros a puerta nuestros");
					Assert.That (wb.Worksheet ("Línea Temporal").LastRowUsed ().RowNumber (), Is.EqualTo (4));
					Assert.That (wb.Worksheet ("Línea Temporal").Cell (2, 2).GetString (), Is.EqualTo ("Tiro a puerta"));
					Assert.That (wb.Worksheet ("Línea Temporal").Cell (3, 6).GetString (), Is.EqualTo ("2ª parte"));
					var js = wb.Worksheet ("Jugadores");
					Assert.That (js.Cell (1, 3).GetString (), Is.EqualTo ("Eventos"));
					Assert.That (js.Cell (2, 3).GetValue<int> (), Is.EqualTo (2), "el jugador con más eventos va primero");
					int total = Enumerable.Range (2, 30).First (r => js.Cell (r, 1).GetString () == "Total");
					Assert.That (js.Cell (total, 3).FormulaA1, Is.EqualTo ("SUM(C2:C" + (total - 1) + ")"), "fila de totales con fórmula real");
				}

				// Búsqueda global: por dorsal/jugador y sin tildes; Intro va al evento
				vm.OpenSearchCommand.Execute (null);
				Assert.That (vm.Search.IsOpen);
				vm.Search.Query = "falta " + ten.Player.Number;
				Assert.That (vm.Search.Results.Count, Is.EqualTo (1));
				var target = vm.Project.Timeline.First (e => e.EventType.Name == "Falta cometida" && PlayersViewModel.Has (e, ten.Player));
				vm.Search.Pick ();
				Assert.That (vm.Section, Is.EqualTo (Section.Analysis));
				Assert.That (vm.Timeline.Selected, Is.SameAs (target));
				Assert.That (fake.Pos, Is.EqualTo (target.Start.MSeconds));
				vm.Search.Query = "estadisticas";
				Assert.That (vm.Search.Results.Single ().Title, Is.EqualTo ("Ir a Estadísticas"));

				// Preferencias: pausar al etiquetar, y se guardan
				vm.Prefs.PauseOnTag = true;
				player.Playing = true; fake.Playing = true;
				fake.Log = "";
				falta.Tag.Execute (falta);
				Assert.That (fake.Log, Does.Contain ("pause;"));
				Assert.That (PreferencesViewModel.Load (Path.Combine (dir)).PauseOnTag, Is.True);

				// Se guarda y se recupera
				var reopened = new AppServices (dir).DB.GetProject (vm.Project.ID);
				Assert.That (reopened.Periods.Count, Is.EqualTo (2));
				Assert.That (reopened.Timeline.Count (e => e.Players?.Count > 0), Is.EqualTo (3));

				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots)) {
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "estadisticas-jugadores.png"));
					vm.ShowSectionCommand.Execute (Section.Analysis);
					Dispatcher.UIThread.RunJobs ();
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "analisis-jugadores.png"));
				}
			} finally {
				Directory.Delete (dir, true);
			}
		}
	}
}
