//
//  Copyright (C) 2026 AnalizadorMatch contributors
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
	public class TestMatchClock
	{
		[Test]
		public void ClockCountsRealSecondChangesSoItNeverDrifts ()
		{
			// Cambios reales del reloj: corre 1 s, para ~5 s (paradas no uniformes) y sigue
			var ticks = new List<int> { 1000, 2000, 3000, 8100, 9100, 10100 };
			Assert.That (MatchClockViewModel.SecondsElapsed (ticks, 500, 500), Is.EqualTo (0));
			Assert.That (MatchClockViewModel.SecondsElapsed (ticks, 500, 3500), Is.EqualTo (3));
			Assert.That (MatchClockViewModel.SecondsElapsed (ticks, 500, 8000), Is.EqualTo (3), "parado: no avanza");
			Assert.That (MatchClockViewModel.SecondsElapsed (ticks, 500, 10100), Is.EqualTo (6));
			Assert.That (MatchClockViewModel.SecondsElapsed (ticks, 8000, 10100), Is.EqualTo (3), "segunda parte desde su inicio");
			Assert.That (MatchClockViewModel.SecondsElapsed (ticks, 1400, 3500), Is.EqualTo (3), "inicio marcado a mano algo tarde: cuenta el primer cambio");
		}

		[Test]
		public void PlayTimeSubtractsStoppedIntervals ()
		{
			var stops = new[] { (10000, 20000), (50000, 55000) };
			Assert.That (MatchClockViewModel.PlayTime (0, 5000, stops), Is.EqualTo (5000));
			Assert.That (MatchClockViewModel.PlayTime (0, 15000, stops), Is.EqualTo (10000), "inside a stop: clock frozen");
			Assert.That (MatchClockViewModel.PlayTime (0, 60000, stops), Is.EqualTo (45000));
			Assert.That (MatchClockViewModel.PlayTime (30000, 60000, stops), Is.EqualTo (25000), "stop before the period start is ignored");
		}

		[AvaloniaTest]
		public void ScoreBarFollowsVideoPosition ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-mc-" + Guid.NewGuid ().ToString ("N"));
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
				var c = vm.Clock;
				Assert.That (c.Clock, Is.EqualTo ("--:--"));

				// 1ª parte empieza en el segundo 100
				player.Position = 100000; vm.Periods.Items [0].Mark.Execute (null);
				player.Position = 160000;
				Assert.That (c.Clock, Is.EqualTo ("1:00"), "running clock");
				Assert.That (c.PeriodText, Is.EqualTo ("1ª parte"));

				// Reloj parado entre 160 s y 190 s (balón fuera)
				c.ToggleStopCommand.Execute (null);
				Assert.That (c.Stopped);
				player.Position = 190000;
				Assert.That (c.Clock, Is.EqualTo ("1:00"), "frozen while stopped");
				c.ToggleStopCommand.Execute (null);
				Assert.That (c.Stopped, Is.False);
				player.Position = 250000;
				Assert.That (c.Clock, Is.EqualTo ("2:00"), "150 s of video - 30 s stopped");
				Assert.That (vm.Project.Timers.Single (t => t.Name == MatchClockViewModel.STOPS).Nodes.Count, Is.EqualTo (1));

				// Goles y faltas cuentan hasta la posición actual
				foreach (var (name, ms) in new[] { ("Gol a favor", 200000), ("Gol en contra", 210000), ("Gol a favor", 220000),
					("Falta cometida", 205000), ("Falta cometida", 206000), ("Falta cometida", 207000), ("Falta cometida", 208000), ("Falta cometida", 209000), ("Falta recibida", 230000) }) {
					var b = vm.Tagging.Buttons.First (x => x.Name == name);
					player.Position = ms;
					b.Tag.Execute (b);
				}
				player.Position = 215000;
				Assert.That (c.Score, Is.EqualTo ("1 – 1"));
				Assert.That (c.FoulsLocal, Is.EqualTo (5));
				Assert.That (c.LocalWarning, "5th foul warning");
				Assert.That (c.FoulsVisitor, Is.EqualTo (0));
				player.Position = 240000;
				Assert.That (c.Score, Is.EqualTo ("2 – 1"));
				Assert.That (c.FoulsVisitor, Is.EqualTo (1));
				player.Position = 150000;
				Assert.That (c.Score, Is.EqualTo ("0 – 0"), "going back rewinds the scoreboard");

				// Persistencia
				var re = new AppServices (dir).DB.GetProject (vm.Project.ID);
				Assert.That (re.Timers.Single (t => t.Name == MatchClockViewModel.STOPS).Nodes [0].Stop.MSeconds, Is.EqualTo (190000));

				// Al 2º clic sobre el mismo punto se cancela la parada abierta
				player.Position = 300000;
				c.ToggleStopCommand.Execute (null);
				c.ToggleStopCommand.Execute (null);
				Assert.That (c.Stopped, Is.False);
				Assert.That (vm.Project.Timers.Single (t => t.Name == MatchClockViewModel.STOPS).Nodes.Count, Is.EqualTo (1));

				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots)) {
					player.Position = 215000;
					Dispatcher.UIThread.RunJobs ();
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "marcador.png"));
				}
			} finally {
				Directory.Delete (dir, true);
			}
		}

		[AvaloniaTest]
		public void WithScoreboardClockStartsAt20AndCountsDownWhenItRuns ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-mc-" + Guid.NewGuid ().ToString ("N"));
			try {
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = p, Duration = new Time (2400000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => new FakePlayer ());
				var vm = new MainWindowViewModel (projects, player);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				vm.Project.Scoreboard = new ScoreboardInfo { PulseX = 0.5, PulseY = 0.1, PulseW = 0.02, PulseH = 0.02 };
				vm.Setup.ApplyStops (new System.Collections.Generic.List<(int, int)> { (0, 14000) });
				player.Position = 5000;
				Assert.That (vm.Clock.Clock, Is.EqualTo ("20:00"), "reloj parado al principio");
				vm.Project.Scoreboard.StartMs = 14000;
				player.Position = 13000;
				Assert.That (vm.Clock.Clock, Is.EqualTo ("20:00"));
				player.Position = 74000;
				Assert.That (vm.Clock.Clock, Is.EqualTo ("19:00"), "60 s después de que el reloj empiece a correr");
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}
	}
}
