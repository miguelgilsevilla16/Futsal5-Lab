//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Futsal5Lab.App;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.App.Views;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Multimedia.GStreamer;
using Futsal5Lab.Multimedia.GStreamer.Interop;
using NUnit.Framework;
using SkiaSharp;

namespace Tests.App
{
	/// <summary>Listas de jugadas, reproducción seguida y dibujos en la reproducción y en los vídeos exportados.</summary>
	public class TestPlaylists
	{
		static readonly SketchShape Line = new SketchShape { Kind = "line", X1 = 0, Y1 = 0.5, X2 = 1, Y2 = 0.5, Color = "#FF0000" };

		static TimelineEvent Ev (string name, int a, int b) =>
			new TimelineEvent { EventType = new AnalysisEventType { Name = name }, Start = new Time (a), Stop = new Time (b), EventTime = new Time (a) };

		static PlayerViewModel Opened (FakePlayer fake)
		{
			var p = new PlayerViewModel (() => fake);
			p.Open (new MediaFile { FilePath = "x.mp4", Duration = new Time (60000), Fps = 25 });
			return p;
		}

		[AvaloniaTest]
		public void BuildOrderAndPlayAListInOneGo ()
		{
			var fake = new FakePlayer ();
			var player = Opened (fake);
			var p = new Project ();
			TimelineEvent selected = null;
			int saves = 0;
			var vm = new PlaylistsViewModel (p, player, () => selected, () => saves++);
			vm.AddSelectedCommand.Execute (null);
			Assert.That (p.Playlists, Is.Empty, "sin evento seleccionado no se crea nada");
			Assert.That (vm.Message, Does.Contain ("Selecciona"));

			foreach (var e in new [] { Ev ("Tiro", 1000, 3000), Ev ("Córner", 10000, 12000), Ev ("Tiro", 20000, 21000) }) {
				selected = e;
				vm.AddSelectedCommand.Execute (null);
			}
			Assert.That (vm.Add (Ev ("Nota", 5000, 5000)), Is.False, "sin duración");
			Assert.That (p.Playlists.Single ().Name, Is.EqualTo ("Lista 1"));
			vm.UpCommand.Execute (vm.Rows [2]);
			vm.DownCommand.Execute (vm.Rows [2]); // la última no baja más
			long [] Starts () => ClipExportViewModel.SegmentsOf (vm.Selected).Select (c => c.StartMs).ToArray ();
			Assert.That (Starts (), Is.EqualTo (new [] { 1000L, 20000L, 10000L }));
			Assert.That (saves, Is.EqualTo (4));

			// La segunda jugada a cámara lenta: velocidad propia y vuelta a la anterior al acabar
			((Futsal5Lab.Core.Store.Playlists.PlaylistPlayElement)vm.Selected.Elements [1]).Play.Rate = 0.5f;
			player.Rate = 1.5;
			vm.PlayCommand.Execute (null);
			Assert.That (fake.Pos, Is.EqualTo (1000));
			Assert.That (fake.Rate, Is.EqualTo (1));
			Assert.That (vm.Rows.Select (r => r.Current), Is.EqualTo (new [] { true, false, false }));
			// Pausar y seguir no corta la lista
			player.PlayPauseCommand.Execute (null);
			player.PlayPauseCommand.Execute (null);
			fake.Pos = 3000;
			player.Tick ();
			Assert.That (fake.Pos, Is.EqualTo (20000));
			Assert.That (fake.Rate, Is.EqualTo (0.5));
			Assert.That (vm.Rows [1].Current, Is.True);
			fake.Pos = 21010;
			player.Tick ();
			Assert.That (fake.Pos, Is.EqualTo (10000));
			fake.Pos = 12000;
			player.Tick ();
			Assert.That (fake.Playing, Is.False, "se para al acabar");
			Assert.That (fake.Rate, Is.EqualTo (1.5));
			Assert.That (vm.Rows.Any (r => r.Current), Is.False);

			// Desde la segunda; mover el vídeo a mano corta la lista
			vm.PlayRowCommand.Execute (vm.Rows [1]);
			Assert.That (fake.Pos, Is.EqualTo (20000));
			player.Position = 40000;
			fake.Pos = 50000;
			player.Tick ();
			Assert.That (fake.Pos, Is.EqualTo (50000));
			Assert.That (fake.Playing, Is.True);

			vm.RemoveCommand.Execute (vm.Rows [0]);
			Assert.That (Starts (), Is.EqualTo (new [] { 20000L, 10000L }));
			vm.NewName = " Charla ";
			vm.CreateCommand.Execute (null);
			Assert.That (vm.Selected.Name, Is.EqualTo ("Charla"));
			Assert.That (vm.IsEmptyList, Is.True);
			vm.DeleteListCommand.Execute (null);
			Assert.That (p.Playlists.Count, Is.EqualTo (2), "pide confirmación");
			vm.DeleteListCommand.Execute (null);
			Assert.That (p.Playlists.Count, Is.EqualTo (1));
		}

		[AvaloniaTest]
		public async Task SavedSketchStopsPlaybackAndThenGoesOn ()
		{
			var fake = new FakePlayer ();
			var player = Opened (fake);
			var p = new Project ();
			p.FrameSketches.Add (new FrameSketch { TimeMs = 5000, Shapes = { Line } });
			bool on = true;
			var gate = new TaskCompletionSource ();
			var vm = new SketchPlaybackViewModel (p, player, ms => { var b = new SKBitmap (64, 36); b.Erase (SKColors.Green); return b; }, () => on) { Wait = () => gate.Task };
			void At (int ms) { fake.Pos = ms; player.Tick (); }

			At (4900);
			At (5000);
			Assert.That (player.Holding, Is.False, "en pausa no salta");
			player.Position = 4900;
			player.PlaySegment (4900, 5050);
			At (5060);
			Assert.That (player.Holding, Is.True);
			Assert.That (fake.Playing, Is.False);
			for (int i = 0; i < 200 && vm.Image == null; i++) { await Task.Delay (10); Dispatcher.UIThread.RunJobs (); }
			Assert.That (vm.Image, Is.Not.Null);
			gate.SetResult ();
			for (int i = 0; i < 200 && player.Holding; i++) { await Task.Delay (10); Dispatcher.UIThread.RunJobs (); }
			Assert.That (vm.Image, Is.Null);
			Assert.That (fake.Playing, Is.True, "sigue");
			player.Tick ();
			Assert.That (fake.Playing, Is.False, "y respeta el final del evento");

			// Espacio lo quita antes; un salto por encima no lo enseña; desactivado tampoco
			gate = new TaskCompletionSource ();
			player.Position = 4950;
			fake.Playing = true;
			At (5010);
			Assert.That (player.Holding, Is.True);
			player.PlayPauseCommand.Execute (null);
			Assert.That (player.Holding, Is.False);
			Assert.That (fake.Playing, Is.True);
			player.Position = 1000;
			At (9000);
			Assert.That (player.Holding, Is.False);
			on = false;
			player.Position = 4950;
			At (5010);
			Assert.That (player.Holding, Is.False);
		}

		[Test]
		public void ClipsAreCutAtTheSketches ()
		{
			var clip = new ClipSegment (1000, 4000, 0.5, "Tiro");
			var sk = new [] {
				new FrameSketch { TimeMs = 3000, Shapes = { Line } }, new FrameSketch { TimeMs = 1000, Shapes = { Line } },
				new FrameSketch { TimeMs = 5000, Shapes = { Line } }, new FrameSketch { TimeMs = 2000 },
			};
			var r = ClipExportViewModel.WithSketches (new [] { clip }, sk);
			Assert.That (r.Select (x => (x.Sketch?.TimeMs, x.Clip.StartMs, x.Clip.DurationMs, x.Clip.Rate)), Is.EqualTo (new (int?, long, long, double) [] {
				(1000, 1000, 3000, 1), (null, 1000, 2000, 0.5), (3000, 3000, 3000, 1), (null, 3000, 2000, 0.5)
			}), "el del final del clip y el vacío no entran");
			Assert.That (ClipExportViewModel.WithSketches (new [] { clip }, null).Single ().Clip, Is.EqualTo (clip));
		}

		[Test]
		public void ClipsCanBeFilteredByPlayer ()
		{
			var p = new Project ();
			var ana = new Player { Number = 7, Name = "Ana" };
			var a = Ev ("Tiro", 1000, 2000);
			a.Players = new List<Player> { ana };
			p.Timeline.Add (a);
			p.Timeline.Add (Ev ("Tiro", 5000, 6000));
			var vm = new ClipExportViewModel (p, () => { });
			Assert.That (vm.PlayerChoices, Is.EqualTo (new [] { ClipExportViewModel.ALL_PLAYERS, "7 · Ana" }));
			Assert.That (vm.ClipCount, Is.EqualTo (2));
			vm.Player = "7 · Ana";
			Assert.That (vm.ClipCount, Is.EqualTo (1));
		}

		/// <summary>Exportación real: el dibujo está en el vídeo, 3 s, en su sitio, y el audio no se desplaza.</summary>
		[AvaloniaTest]
		public async Task ExportedVideoStopsOnTheSketch ()
		{
			try {
				Gst.Init ();
			} catch (Exception ex) {
				Assert.Ignore ("Sin GStreamer: " + ex.Message);
			}
			string dir = Path.Combine (Path.GetTempPath (), "am-sk-" + Guid.NewGuid ().ToString ("N"));
			Directory.CreateDirectory (dir);
			try {
				string src = Path.Combine (dir, "p.mp4"), output = Path.Combine (dir, "o.mp4");
				string enc = Gst.HasElement ("x264enc") ? "x264enc speed-preset=ultrafast key-int-max=25 ! h264parse" : Gst.HasElement ("openh264enc") ? "openh264enc ! h264parse" : null;
				if (enc == null)
					Assert.Ignore ("Sin codificador H.264");
				string aenc = Gst.HasElement ("avenc_aac") ? "avenc_aac" : "voaacenc";
				Run ("videotestsrc num-buffers=150 pattern=green ! video/x-raw,width=320,height=180,framerate=25/1 ! videoconvert ! " + enc + " ! mp4mux name=m ! filesink location=\"" + src.Replace ("\\", "/") +
					"\" audiotestsrc num-buffers=258 ! audioconvert ! " + aenc + " ! m.");
				_ = new AppServices (Path.Combine (dir, "datos")); // carga los ajustes de exportación
				var p = new Project ();
				p.Description = new ProjectDescription ();
				p.Description.FileSet = new MediaFileSet { new GstDiscoverer ().DiscoverFile (src, false) };
				p.Timeline.Add (Ev ("Tiro", 1000, 4000));
				p.FrameSketches.Add (new FrameSketch { TimeMs = 2000, Shapes = { Line } });
				var vm = new ClipExportViewModel (p, () => { }, ms => { using var s = new Futsal5Lab.App.Scoreboard.GstFrameSource (src); return s.GetFullFrame (ms); });
				vm.Export (output);
				await vm.Exporting;
				Dispatcher.UIThread.RunJobs ();
				Assert.That (vm.Status, Does.StartWith ("Exportados"), vm.Status);
				var info = new GstDiscoverer ().DiscoverFile (output, false);
				Assert.That (info.Duration.MSeconds, Is.EqualTo (6000).Within (150));
				using var frames = new Futsal5Lab.App.Scoreboard.GstFrameSource (output);
				bool Red (int ms) { using var f = frames.GetFullFrame (ms); var c = f.GetPixel (f.Width * 3 / 4, f.Height / 2); return c.Red > 150 && c.Green < 100; }
				Assert.That (new [] { 500, 2500, 5000 }.Select (Red), Is.EqualTo (new [] { false, true, false }));
			} finally {
				Directory.Delete (dir, true);
			}
		}

		static void Run (string desc)
		{
			IntPtr pipe = Native.gst_parse_launch (desc, out IntPtr error);
			Gst.ThrowIfError (error, "test");
			Native.gst_element_set_state (pipe, GstState.Playing);
			IntPtr bus = Native.gst_element_get_bus (pipe);
			IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 30UL * 1000000000UL, GstMessageType.Eos | GstMessageType.Error);
			Native.gst_mini_object_unref (msg);
			Native.gst_object_unref (bus);
			Native.gst_element_set_state (pipe, GstState.Null);
			Native.gst_object_unref (pipe);
		}

		[AvaloniaTest]
		public void RosterOfAnExistingMatchCanBeReplaced ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-ro-" + Guid.NewGuid ().ToString ("N"));
			try {
				var fake = new FakePlayer ();
				var projects = new ProjectsViewModel (new AppServices (dir), f => new MediaFile { FilePath = f, Duration = new Time (600000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => fake);
				var vm = new MainWindowViewModel (projects, player);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				void Pick (int n) => vm.Players.ToggleCommand.Execute (vm.Players.Chips.Single (c => c.Player.Number == n));
				Pick (7);
				Pick (12);
				var seven = vm.Players.CourtChips.First (c => c.Player.Number == 7).Player.ID;

				// Plantilla creada después del partido, con menos jugadores
				var t = new Futsal5Lab.Core.Store.Templates.Team { Name = "Juvenil", TeamName = "Juvenil A" };
				t.List.Clear ();
				foreach (int n in new [] { 1, 4, 5, 7, 9, 10 })
					t.List.Add (new Player { Number = n, Name = "Nombre" + n, Position = n == 1 ? Lineups.GOALKEEPER : "" });
				projects.Services.Teams.Save (t);
				vm.Players.OpenRosters ();
				Assert.That (vm.Players.Rosters, Does.Contain ("Juvenil"));
				Assert.That (vm.Players.ApplyRosterCommand.CanExecute (null), Is.False);
				vm.Players.Roster = "Juvenil";
				vm.Players.ApplyRosterCommand.Execute (null);

				Assert.That (vm.Players.CourtChips.Select (c => c.Player.ID), Does.Contain (seven), "sigue en pista");
				Assert.That (vm.Players.CourtChips.First (c => c.Player.ID == seven).Player.Name, Is.EqualTo ("Nombre7"));
				Assert.That (vm.Players.Chips.Select (c => c.Player.Number), Is.EqualTo (new [] { 1, 4, 5, 7, 9, 10, 12 }), "el 12 estaba marcado: se conserva");
				Assert.That (vm.Clock.LocalName, Is.EqualTo ("Juvenil A"));
				foreach (int n in new [] { 1, 4, 5 })
					Pick (n);
				Assert.That (vm.Players.CourtFull, Is.True);
				var saved = projects.Services.DB.GetProject (vm.Project.ID);
				Assert.That (Lineups.OnCourt (saved, false, 0).Select (p => p.Name), Is.EquivalentTo (new [] { "Nombre7", "Jugador 12", "Nombre1", "Nombre4", "Nombre5" }));

				// Plantilla vacía: se avisa en vez de dejar el partido sin jugadores
				projects.Services.Teams.Save (new Futsal5Lab.Core.Store.Templates.Team { Name = "Vacía", TeamName = "Vacía", List = new List<Player> () });
				vm.Players.OpenRosters ();
				vm.Players.Roster = "Vacía";
				vm.Players.ApplyRosterCommand.Execute (null);
				Assert.That (vm.Players.RosterMessage, Does.Contain ("no tiene jugadores"));
				Assert.That (vm.Players.CourtFull, Is.True);
				projects.TemplatesChanged (); // como hace el editor al guardar: sin ello el desplegable descarta el nombre
				projects.HomeTeam = "Vacía";
				Assert.That (projects.HomeTeamWarning, Does.Contain ("no tiene jugadores"));
				projects.HomeTeam = "Juvenil";
				Assert.That (projects.HomeTeamWarning, Is.Null);

				// Editor: una fila con solo dorsal ya no se pierde en silencio, y con solo apellido vale como nombre
				var ed = new TeamEditorViewModel (projects.Services) { SelectedName = "Vacía" };
				ed.Rows [^1].Number = 8;
				Assert.That (ed.SavePending (), Does.Contain ("sin nombre (dorsal 8)"));
				ed.Rows [0].LastName = "García";
				Assert.That (ed.SavePending (), Is.Null);
				Assert.That (projects.Services.Teams.Load ("Vacía").List.Single ().Name, Is.EqualTo ("García"));

				// Plantilla que no se puede guardar: el aviso se ve también fuera de «Plantillas», y se quita al corregirlo
				vm.ShowSectionCommand.Execute (Section.Teams);
				vm.Teams.ReloadNames ();
				vm.Teams.SelectedName = "Juvenil";
				vm.Teams.Rows [0].Number = 4;
				vm.ShowSectionCommand.Execute (Section.Analysis);
				Assert.That (vm.ErrorNotice, Does.Contain ("«Juvenil» no se ha guardado").And.Contain ("repetido"));
				vm.ShowSectionCommand.Execute (Section.Teams);
				vm.Teams.Rows [0].Number = 1;
				vm.ShowSectionCommand.Execute (Section.Analysis);
				Assert.That (vm.ErrorNotice, Is.Null);

				// Otro nombre con el mismo dorsal es otra persona: el que ya jugó se conserva
				var t2 = projects.Services.Teams.Load ("Juvenil");
				t2.List.RemoveAll (p => p.Number == 7);
				t2.List.Add (new Player { Number = 7, Name = "Otro" });
				Lineups.ReplaceRoster (vm.Project, false, t2);
				Assert.That (vm.Project.LocalTeamTemplate.List.Where (p => p.Number == 7).Select (p => p.Name), Is.EquivalentTo (new [] { "Otro", "Nombre7" }));
				Dispatcher.UIThread.RunJobs ();
				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots))
					w.CaptureRenderedFrame ()?.Save (Path.Combine (shots, "plantilla.png"));
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}

		[AvaloniaTest]
		public void PanelIsUsableFromTheWindowAndStatistics ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-pl-" + Guid.NewGuid ().ToString ("N"));
			try {
				var fake = new FakePlayer ();
				var projects = new ProjectsViewModel (new AppServices (dir), f => new MediaFile { FilePath = f, Duration = new Time (600000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => fake);
				var vm = new MainWindowViewModel (projects, player);
				vm.Prefs.AskZone = false;
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				foreach (var (name, ms) in new [] { ("Córner", 60000), ("Tiro a puerta", 120000), ("Gol a favor", 180000) }) {
					player.Position = ms;
					var b = vm.Tagging.Buttons.First (x => x.Name == name);
					b.Tag.Execute (b);
				}
				vm.ShowSectionCommand.Execute (Section.Statistics);
				foreach (var row in vm.Statistics.LogItems)
					vm.Statistics.AddEventToListCommand.Execute (row);
				vm.ShowSectionCommand.Execute (Section.Analysis);
				Assert.That (vm.Playlists.Rows.Count, Is.EqualTo (3));
				Assert.That (projects.Services.DB.GetProject (vm.Project.ID).Playlists.Single ().Elements.Count, Is.EqualTo (3), "guardada");
				Assert.That (vm.Playlists.Rows [0].Title, Does.StartWith ("Córner"));
				vm.Playlists.PlayCommand.Execute (null);
				Dispatcher.UIThread.RunJobs ();
				// Los iconos se ven sobre el fondo oscuro (el CSS del tema llega a las formas del SVG)
				var remove = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants (w).OfType<Avalonia.Controls.Button> ()
					.First (x => Avalonia.Automation.AutomationProperties.GetName (x) == "Quitar de la lista");
				var at = Avalonia.VisualExtensions.TranslatePoint (remove, default, w).Value;
				using (var ms = new MemoryStream ()) {
					w.CaptureRenderedFrame ().Save (ms);
					ms.Position = 0;
					using var shot = SKBitmap.Decode (ms);
					int light = Enumerable.Range (0, 24 * 24).Max (i => (int)shot.GetPixel ((int)at.X + i % 24, (int)at.Y + i / 24).Green);
					Assert.That (light, Is.GreaterThan (120));
				}
				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots))
					w.CaptureRenderedFrame ()?.Save (Path.Combine (shots, "listas.png"));
				Assert.That (AppInfo.SuggestionsUrl, Is.EqualTo ("https://tally.so/r/Z9JLR5?version=" + AppInfo.VersionText));
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}
	}
}
