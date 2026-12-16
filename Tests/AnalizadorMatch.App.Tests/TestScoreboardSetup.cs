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
using System.Threading;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using AnalizadorMatch.App;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Views;
using AnalizadorMatch.Core.Store;

namespace Tests.App
{
	public class TestScoreboardSetup
	{
		static void Wait (Func<bool> done, int seconds = 90)
		{
			var end = DateTime.UtcNow.AddSeconds (seconds);
			while (!done () && DateTime.UtcNow < end) {
				Dispatcher.UIThread.RunJobs ();
				Thread.Sleep (20);
			}
			Assert.That (done (), "timeout");
		}

		static MainWindowViewModel Open (string dir, Func<string, AnalizadorMatch.App.Scoreboard.IFrameSource> factory, out MainWindow w)
		{
			var projects = new ProjectsViewModel (new AppServices (dir),
				p => new MediaFile { FilePath = p, Duration = new Time (120000), Fps = 25, HasVideo = true });
			var vm = new MainWindowViewModel (projects, new PlayerViewModel (() => new FakePlayer ())) { FrameSourceFactory = factory };
			w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			projects.VideoPath = "/videos/partido.mp4";
			projects.CreateCommand.Execute (null);
			return vm;
		}

		[AvaloniaTest]
		public void FindsConfirmsAndMarksStops ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-sb-" + Guid.NewGuid ().ToString ("N"));
			try {
				var vm = Open (dir, _ => new TestScoreboard.Synthetic { Stops = new [] { (20000, 45000), (80000, 90000) } }, out var w);
				Assert.That (vm.Setup.IsOpen, "se abre al cargar el vídeo");
				var video = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants (w).OfType<VideoHost> ().First ();
				Assert.That (video.Width, Is.EqualTo (1), "el vídeo nativo no debe tapar la ventana emergente");
				Wait (() => vm.Setup.State != SetupState.Searching);
				Assert.That (vm.Setup.State, Is.EqualTo (SetupState.Found));
				Assert.That (vm.Setup.Crop, Is.Not.Null, "ampliación de la zona");
				vm.Setup.ConfirmCommand.Execute (null);
				Assert.That (vm.Project.Scoreboard, Is.Not.Null);
				Assert.That (vm.Project.Scoreboard.NoClock, Is.False);
				Wait (() => !vm.Setup.IsScanning && vm.Project.Timers.Any (t => t.Nodes.Count > 0));
				var nodes = vm.Project.Timers.First (t => t.Name == MatchClockViewModel.STOPS).Nodes;
				Assert.That (nodes.Count, Is.EqualTo (2));
				Assert.That (nodes [0].Start.MSeconds, Is.InRange (18000, 22000));
				Assert.That (nodes [1].Stop.MSeconds, Is.InRange (88000, 92000));
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}

		[AvaloniaTest]
		public void NotFoundAsksForManualAreaAndNoClockIsAnOption ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-sb-" + Guid.NewGuid ().ToString ("N"));
			try {
				var vm = Open (dir, _ => new TestScoreboard.Synthetic { Stops = new [] { (0, 10000000) } }, out var w);
				Wait (() => vm.Setup.State != SetupState.Searching);
				Assert.That (vm.Setup.State, Is.EqualTo (SetupState.Manual));
				Assert.That (vm.Setup.CanConfirm, Is.False, "sin zona dibujada no se puede confirmar");
				vm.Setup.Region = new Rect (0.4, 0.1, 0.1, 0.05);
				Assert.That (vm.Setup.CanConfirm);
				vm.Setup.ConfirmCommand.Execute (null);
				Assert.That (vm.Project.Scoreboard.Manual);
				vm.Setup.RedoCommand.Execute (null);
				vm.Setup.NoClockCommand.Execute (null);
				Assert.That (vm.Project.Scoreboard.NoClock);
				Assert.That (vm.Setup.IsOpen, Is.False);
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}

		[AvaloniaTest]
		public void ButtonsNeverKeepFocusSoSpaceDoesNotRepeatTheLastEvent ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-sb-" + Guid.NewGuid ().ToString ("N"));
			try {
				var vm = Open (dir, null, out var w);
				var buttons = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants (w).OfType<Avalonia.Controls.Button> ().ToList ();
				Assert.That (buttons, Is.Not.Empty);
				Assert.That (buttons.Where (b => b.Focusable && b is not Avalonia.Controls.RadioButton).Select (b => b.GetType ().Name + ":" + b.Name).ToList (), Is.Empty, "ningún botón debe poder recibir el foco");
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}

		[AvaloniaTest]
		public void UserClipFlowStartsTheClockWhenTheScoreboardMoves ()
		{
			string d = AppContext.BaseDirectory;
			while (d != null && !Directory.Exists (Path.Combine (d, "docs", "muestras")))
				d = Path.GetDirectoryName (d);
			string path = d == null ? null : Path.Combine (d, "docs", "muestras", "prueba-largo.mp4");
			if (path == null || !File.Exists (path) || !File.Exists ("/usr/lib/x86_64-linux-gnu/libgstreamer-1.0.so.0") && Environment.GetEnvironmentVariable ("GSTREAMER_1_0_ROOT_MSVC_X86_64") == null)
				Assert.Ignore ("sin muestra o GStreamer");
			string dir = Path.Combine (Path.GetTempPath (), "am-sb-" + Guid.NewGuid ().ToString ("N"));
			try {
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = path, Duration = new Time (139000), Fps = 30, HasVideo = true, VideoWidth = 1274, VideoHeight = 720 });
				var player = new PlayerViewModel (() => new FakePlayer ());
				AnalizadorMatch.App.Scoreboard.ScoreboardDetector.Log = m => TestContext.Progress.WriteLine ("   " + m);
				var vm = new MainWindowViewModel (projects, player) { FrameSourceFactory = p => new AnalizadorMatch.App.Scoreboard.GstFrameSource (p) };
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = path;
				projects.CreateCommand.Execute (null);
				Wait (() => vm.Setup.State != SetupState.Searching);
				vm.Setup.DrawCommand.Execute (null);
				vm.Setup.Region = new Rect (170 / 1274.0, 291 / 720.0, 22 / 1274.0, 8 / 720.0);   // solo los dígitos del tiempo
				vm.Setup.ConfirmCommand.Execute (null);
				Wait (() => vm.Project.Scoreboard.StartMs != null && !vm.Setup.IsScanning);
				Assert.That (vm.Project.Scoreboard.StartMs, Is.InRange (100000, 102000), "inicio con precisión de ~1 s");
				player.Position = 50000;
				Assert.That (vm.Clock.Clock, Is.EqualTo ("20:00"));
				TestContext.Progress.WriteLine ("TICKS " + string.Join (",", vm.Project.Scoreboard.Ticks ?? new System.Collections.Generic.List<int> ()));
				foreach (int pos in new[] { 102000, 110000, 113000, 114000, 116000, 120000, 125000 }) {
					player.Position = pos;
					TestContext.Progress.WriteLine ("AUTO " + pos + " " + vm.Clock.Clock);
				}
				player.Position = 116000;
				Assert.That (vm.Clock.Clock, Is.EqualTo ("19:47"), "primera parada del vídeo de prueba");
				player.Position = 130000;
				Assert.That (vm.Clock.Clock, Is.Not.EqualTo ("20:00"), "el reloj debe estar bajando");
				// Marcando el inicio a mano también tiene que bajar
				vm.Project.Scoreboard.StartMs = null;
				player.Position = 100500;
				vm.Periods.Items [0].Mark.Execute (null);
				player.Position = 101500;
				Assert.That (vm.Clock.Clock, Is.EqualTo ("19:59"));
				player.Position = 130000;
				Assert.That (vm.Clock.Clock, Is.Not.EqualTo ("20:00"));
				Assert.That (vm.Clock.Clock, Does.StartWith ("19:"));
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}
	}
}
