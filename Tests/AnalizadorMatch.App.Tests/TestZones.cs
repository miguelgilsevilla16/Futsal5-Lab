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
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Threading;
using AnalizadorMatch.App;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Views;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestZones
	{
		[Test]
		public void ZoneLabelsSplitThePitchInThirds ()
		{
			Assert.That (ZoneViewModel.Label (0.1, 0.5), Is.EqualTo ("Campo propio · centro"));
			Assert.That (ZoneViewModel.Label (0.9, 0.1), Is.EqualTo ("Campo rival · izquierda"));
			Assert.That (ZoneViewModel.Label (0.5, 0.9), Is.EqualTo ("Zona media · derecha"));
		}

		[AvaloniaTest]
		public void ClickOnThePitchStoresTheZoneOfTheEvent ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-zone-" + Guid.NewGuid ().ToString ("N"));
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
				Assert.That (vm.Zone.HasZone, Is.False);
				var tiro = vm.Tagging.Buttons.First (b => b.Name == "Tiro a puerta");
				player.Position = 60000;
				tiro.Tag.Execute (tiro);
				Assert.That (vm.Zone.ZoneText, Does.StartWith ("Haga clic"));
				// Al etiquetar se abre el campo grande (y el vídeo nativo se oculta para que no lo tape)
				Assert.That (vm.Zone.Asking, "campo grande abierto");
				Assert.That (vm.Zone.AskTitle, Does.Contain ("Tiro a puerta"));
				// Primero pregunta hacia dónde ataca: sin eso, el clic no marca nada
				Assert.That (vm.Zone.NeedsSide);
				Assert.That (vm.Zone.SideQuestion, Does.Contain ("1ª parte"));
				Dispatcher.UIThread.RunJobs ();
				if (!string.IsNullOrEmpty (Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR")))
					w.CaptureRenderedFrame ().Save (Path.Combine (Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR"), "zona-sentido.png"));
				vm.Zone.PickCommand.Execute (new Point (0.5, 0.5));
				Assert.That (ZoneViewModel.Of (vm.Project.Timeline.Last ()), Is.Null);
				vm.Zone.SetSideCommand.Execute ("R");
				Assert.That (vm.Zone.NeedsSide, Is.False);
				Assert.That (vm.Zone.Attack, Is.EqualTo ("→"));
				Dispatcher.UIThread.RunJobs ();
				string shots0 = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots0))
					w.CaptureRenderedFrame ().Save (Path.Combine (shots0, "zona-grande.png"));

				// Clic real en el campo grande: a 3/4 del largo y en el centro → campo rival
				var pitch = w.GetVisualDescendants ().OfType<PitchControl> ().First (c => c.Name == "ZoneAskPitch");
				var f = pitch.Field;
				var at = pitch.TranslatePoint (new Point (f.X + 0.75 * f.Width, f.Y + 0.5 * f.Height), w).Value;
				w.MouseDown (at, MouseButton.Left);
				w.MouseUp (at, MouseButton.Left);
				var p = ZoneViewModel.Of (vm.Project.Timeline.Last ());
				Assert.That (p, Is.Not.Null);
				Assert.That (p.X, Is.EqualTo (0.75).Within (0.02));
				Assert.That (p.Y, Is.EqualTo (0.5).Within (0.02));
				Assert.That (vm.Zone.ZoneText, Does.Contain ("Campo rival · centro"));
				Assert.That (vm.Zone.Asking, Is.False, "se cierra al elegir");

				// El minicampo abre el grande; Esc lo cierra sin cambiar la zona
				var small = w.GetVisualDescendants ().OfType<PitchControl> ().First (c => c.Name == "ZonePitch");
				Dispatcher.UIThread.RunJobs ();
				var sf = small.Field;
				var sat = small.TranslatePoint (new Point (sf.X + 0.2 * sf.Width, sf.Y + 0.2 * sf.Height), w).Value;
				w.MouseDown (sat, MouseButton.Left);
				w.MouseUp (sat, MouseButton.Left);
				Assert.That (vm.Zone.Asking);
				w.KeyPressQwerty (PhysicalKey.Escape, RawInputModifiers.None);
				Assert.That (vm.Zone.Asking, Is.False);
				Assert.That (ZoneViewModel.Of (vm.Project.Timeline.Last ()).X, Is.EqualTo (0.75).Within (0.02), "Esc no cambia la zona");

				// Sin la preferencia, no se abre
				vm.Prefs.AskZone = false;
				tiro.Tag.Execute (tiro);
				Assert.That (vm.Zone.Asking, Is.False);
				vm.Prefs.AskZone = true;

				// Se guarda en el proyecto
				var re = new AppServices (dir).DB.GetProject (vm.Project.ID);
				Assert.That (ZoneViewModel.Of (re.Timeline.First ()).X, Is.EqualTo (0.75).Within (0.02));

				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots)) {
					Dispatcher.UIThread.RunJobs ();
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "zona.png"));
				}
				vm.Zone.ClearCommand.Execute (null);
				Assert.That (ZoneViewModel.Of (vm.Project.Timeline.Last ()), Is.Null);
			} finally {
				Directory.Delete (dir, true);
			}
		}

		[AvaloniaTest]
		public void HeatMapFiltersByCategoryAndPlayer ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-heat-" + Guid.NewGuid ().ToString ("N"));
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

				var rnd = new Random (3);
				vm.Zone.SetSideCommand.Execute ("R");
				foreach (var (name, n, x0) in new [] { ("Tiro a puerta", 8, 0.7), ("Pérdida", 6, 0.2), ("Recuperación", 5, 0.45) }) {
					var b = vm.Tagging.Buttons.First (t => t.Name == name);
					for (int i = 0; i < n; i++) {
						player.Position = 10000 + 20000 * vm.Project.Timeline.Count;
						b.Tag.Execute (b);
						vm.Zone.PickCommand.Execute (new Point (x0 + 0.25 * rnd.NextDouble (), rnd.NextDouble ()));
						if (i % 2 == 0)
							vm.Players.ToggleEventCommand.Execute (vm.Players.EventChips [0]);
					}
				}
				var st = vm.Statistics;
				st.Refresh ();
				Assert.That (st.HasZones);
				Assert.That (st.HeatPoints.Count, Is.EqualTo (19));
				st.HeatCategory = "Tiro a puerta";
				Assert.That (st.HeatPoints.Count, Is.EqualTo (8));
				Assert.That (st.HeatText, Does.Contain ("campo rival"));
				Assert.That (st.HeatPoints.All (p => p.X >= 0.66), "los tiros están en campo rival");
				st.HeatPlayer = st.HeatPlayers [1];
				Assert.That (st.HeatPoints.Count, Is.EqualTo (4), "tiros del jugador 1");
				using (var ms = new MemoryStream ()) {
					st.SaveExcel (ms);
					ms.Position = 0;
					using var wb = new ClosedXML.Excel.XLWorkbook (ms);
					Assert.That (wb.Worksheet ("Línea Temporal").Cell (2, 9).GetString (), Does.StartWith ("Campo"));
					Assert.That (wb.Worksheet ("Mapas de Calor").Pictures.Count, Is.EqualTo (3), "tres mapas incrustados con eventos con posición");
				}
				st.HeatPlayer = StatisticsViewModel.ALL_PLAYERS;
				st.HeatCategory = StatisticsViewModel.ALL_CATEGORIES;
				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots)) {
					vm.Section = Section.Statistics;
					Dispatcher.UIThread.RunJobs ();
					var sv = w.GetVisualDescendants ().OfType<ScrollViewer> ().First (x => x.FindAncestorOfType<StatisticsView> () != null);
					sv.Offset = new Vector (0, 200);
					Dispatcher.UIThread.RunJobs ();
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "mapa-calor.png"));
				}
			} finally {
				Directory.Delete (dir, true);
			}
		}

		[AvaloniaTest]
		public void AttackSideAlternatesByHalfAndZonesAreStoredTowardsTheRivalGoal ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-side-" + Guid.NewGuid ().ToString ("N"));
			try {
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = p, Duration = new Time (3600000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => new FakePlayer ());
				var vm = new MainWindowViewModel (projects, player);
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				player.Position = 10000;
				vm.Periods.Items [0].Mark.Execute (null);          // 1ª parte
				player.Position = 1500000;
				vm.Periods.Items [1].Mark.Execute (null);          // 2ª parte (mismo vídeo, tras el descanso)
				var tiro = vm.Tagging.Buttons.First (b => b.Name == "Tiro a puerta");

				// 1ª parte: ataca hacia la izquierda; un clic a la izquierda es campo rival
				player.Position = 100000;
				tiro.Tag.Execute (tiro);
				vm.Zone.SetSideCommand.Execute ("L");
				vm.Zone.PickCommand.Execute (new Point (0.1, 0.2));
				var first = vm.Project.Timeline.Last ();
				Assert.That (ZoneViewModel.Of (first).X, Is.EqualTo (0.9).Within (1e-9));
				Assert.That (ZoneViewModel.Of (first).Y, Is.EqualTo (0.8).Within (1e-9));
				Assert.That (vm.Zone.ZoneText, Does.Contain ("Campo rival"));
				Assert.That (vm.Zone.Marks [0].X, Is.EqualTo (0.1).Within (1e-9), "se dibuja donde se ve en el vídeo");

				// 2ª parte: se invierte solo, sin volver a preguntar
				player.Position = 1600000;
				tiro.Tag.Execute (tiro);
				Assert.That (vm.Zone.NeedsSide, Is.False);
				Assert.That (vm.Zone.Attack, Is.EqualTo ("→"));
				Assert.That (vm.Zone.SideQuestion, Does.Contain ("2ª parte"));
				vm.Zone.PickCommand.Execute (new Point (0.9, 0.5));
				Assert.That (ZoneViewModel.Of (vm.Project.Timeline.Last ()).X, Is.EqualTo (0.9).Within (1e-9));

				// Corregir el sentido de la 1ª parte gira sus zonas, no las de la 2ª
				vm.Timeline.Selected = first;
				vm.Zone.SetSideCommand.Execute ("R");
				Assert.That (ZoneViewModel.Of (first).X, Is.EqualTo (0.1).Within (1e-9));
				Assert.That (ZoneViewModel.Of (vm.Project.Timeline.Last ()).X, Is.EqualTo (0.9).Within (1e-9));
				Assert.That (ZoneViewModel.AttacksRightIn (vm.Project, 2), Is.False, "la 2ª parte sigue siendo la contraria");
				var re = new AppServices (dir).DB.GetProject (vm.Project.ID);
				Assert.That (re.Description.AttackRight [1], Is.True);
			} finally {
				Directory.Delete (dir, true);
			}
		}

		[AvaloniaTest]
		public void VideoPausesWhileChoosingTheZoneAndResumesAfter ()
		{
			// Sin ventana: abrir el reproductor con la ventana principal mostrada crea la ventana nativa del vídeo
			string dir = Path.Combine (Path.GetTempPath (), "am-zone3-" + Guid.NewGuid ().ToString ("N"));
			try {
				var fake = new FakePlayer ();
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = p, Duration = new Time (2400000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => fake);
				var vm = new MainWindowViewModel (projects, player);
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				player.Open (vm.Project.Description.FileSet.First ());
				var tiro = vm.Tagging.Buttons.First (b => b.Name == "Tiro a puerta");
				player.PlayPauseCommand.Execute (null);
				Assert.That (fake.Playing);
				tiro.Tag.Execute (tiro);
				Assert.That (vm.Zone.Asking && !fake.Playing, "pausado mientras se elige");
				vm.Zone.SetSideCommand.Execute ("R");
				vm.Zone.PickCommand.Execute (new Point (0.5, 0.5));
				Assert.That (fake.Playing, "sigue reproduciendo");
				// Pausado de antes: sigue pausado al cerrar
				player.PlayPauseCommand.Execute (null);
				tiro.Tag.Execute (tiro);
				vm.Zone.CloseAskCommand.Execute (null);
				Assert.That (fake.Playing, Is.False);
			} finally {
				Directory.Delete (dir, true);
			}
		}

		[AvaloniaTest]
		public void OnlyFieldEventsAskAndTheMapKeepsEveryRecord ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-zone4-" + Guid.NewGuid ().ToString ("N"));
			try {
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = p, Duration = new Time (2400000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => new FakePlayer ());
				var vm = new MainWindowViewModel (projects, player);
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				var names = vm.Tagging.Buttons.Select (b => b.Name).ToList ();
				// Orden y eventos nuevos de la plantilla
				Assert.That (names.IndexOf ("Defensa banda"), Is.LessThan (names.IndexOf ("Banda corta")));
				Assert.That (names, Does.Contain ("Tiro a puerta rival").And.Contain ("Parada de tiro a puerta"));
				// Un evento de juego sin campo no abre la ventana
				var salida = vm.Tagging.Buttons.First (b => b.Name == "Salida de presión");
				salida.Tag.Execute (salida);
				Assert.That (vm.Zone.Asking, Is.False);
				Assert.That (vm.Zone.ZoneText, Does.Contain ("no se marca en el campo"));
				// Tres eventos de campo: el mapa los guarda todos, cada uno con el color de su categoría
				vm.Zone.SetSideCommand.Execute ("R");
				foreach (var (n, x) in new [] { ("Tiro a puerta", 0.8), ("Pérdida", 0.3), ("Recuperación", 0.5) }) {
					var b = vm.Tagging.Buttons.First (t => t.Name == n);
					player.Position += 30000;
					b.Tag.Execute (b);
					Assert.That (vm.Zone.Asking, n);
					vm.Zone.PickCommand.Execute (new Point (x, 0.5));
				}
				Assert.That (vm.Zone.Marks.Count, Is.EqualTo (3));
				Assert.That (vm.Zone.Marks.Count (m => m.Current), Is.EqualTo (1));
				Assert.That (vm.Zone.Marks.Select (m => m.Color).Distinct ().Count (), Is.EqualTo (3));
				// Mapa exportable con leyenda
				var st = vm.Statistics;
				st.Refresh ();
				Assert.That (st.HeatLegend.Select (l => l.Name), Is.EquivalentTo (new [] { "Tiro a puerta", "Pérdida", "Recuperación" }));
				// Solo la vista de estadísticas (la ventana principal crea la del vídeo)
				var view = new StatisticsView { DataContext = st };
				var w = new Avalonia.Controls.Window { Content = view, Width = 1000, Height = 1400 };
				w.Show ();
				Dispatcher.UIThread.RunJobs ();
				string png = Path.Combine (dir, "mapa.png");
				view.ExportMap (png);
				Assert.That (new FileInfo (png).Length, Is.GreaterThan (5000));
				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots)) {
					File.Copy (png, Path.Combine (shots, "mapa-exportado.png"), true);
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "mapa-pantalla.png"));
				}
			} finally {
				Directory.Delete (dir, true);
			}
		}
	}
}
