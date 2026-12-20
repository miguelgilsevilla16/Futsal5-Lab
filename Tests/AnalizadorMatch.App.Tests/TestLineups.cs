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
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using AnalizadorMatch.App;
using AnalizadorMatch.App.Views;
using System.Linq;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;
using NUnit.Framework;

namespace Tests.App
{
	public class TestLineups
	{
		static (Project P, List<Player> Pl) Make ()
		{
			var team = new Team ();
			for (int i = 0; i < 8; i++)
				team.List.Add (team.AddDefaultItem (i));
			var p = new Project {
				Description = new ProjectDescription (), Periods = new List<Period> (), Timers = new List<Timer> (),
				Timeline = new List<TimelineEvent> (), LocalTeamTemplate = team, VisitorTeamTemplate = new Team ()
			};
			// 1ª parte desde 10 s de vídeo
			p.Periods.Add (new Period { Name = "1", Nodes = new List<TimeNode> { new TimeNode { Start = new Time (10000) } } });
			return (p, team.List);
		}

		static void Goal (Project p, string name, int at) =>
			p.Timeline.Add (new TimelineEvent { EventType = new AnalysisEventType { Name = name }, Start = new Time (at - 5000), Stop = new Time (at + 5000), EventTime = new Time (at) });

		[Test]
		public void MinutesPlusMinusAndFivesFollowTheChanges ()
		{
			var (p, pl) = Make ();
			// Quinteto inicial en el saque: 1-5
			foreach (var x in pl.Take (5))
				Lineups.Toggle (p, false, x, 10000);
			Assert.That (Lineups.OnCourt (p, false, 10000).Select (x => x.Number), Is.EquivalentTo (new [] { 1, 2, 3, 4, 5 }));
			// Doble clic en el mismo instante deshace
			Lineups.Toggle (p, false, pl [5], 10000);
			Lineups.Toggle (p, false, pl [5], 10500);
			Assert.That (Lineups.OnCourt (p, false, 10000).Count, Is.EqualTo (5));
			// Gol a favor a los 2:00 de juego; cambio al 5:00: sale el 5, entra el 6; gol en contra a los 8:00
			Goal (p, Lineups.GOAL_FOR, 10000 + 120000);
			Lineups.Toggle (p, false, pl [4], 10000 + 300000);
			Lineups.Toggle (p, false, pl [5], 10000 + 300000);
			Goal (p, Lineups.GOAL_AGAINST, 10000 + 480000);
			// Reloj parado 1 minuto entre 6:00 y 7:00 de vídeo: no cuenta como minutos jugados
			p.Timers.Add (new Timer { Name = MatchTime.STOPS, Nodes = new List<TimeNode> { new TimeNode { Start = new Time (10000 + 360000), Stop = new Time (10000 + 420000) } } });
			int end = 10000 + 600000;
			var rows = Lineups.Players (new [] { (p, end) }, false);
			OnCourtRow R (int n) => rows.Single (r => r.Label.StartsWith (n + " ·"));
			Assert.That (R (1).Minutes, Is.EqualTo ("9:00"), "10 min de vídeo − 1 de parada");
			Assert.That (R (5).Minutes, Is.EqualTo ("5:00"));
			Assert.That (R (6).Minutes, Is.EqualTo ("4:00"));
			Assert.That (R (5).PlusMinus, Is.EqualTo ("+1"));
			Assert.That (R (6).PlusMinus, Is.EqualTo ("-1"));
			Assert.That (R (1).PlusMinus, Is.EqualTo ("0"));
			var fives = Lineups.Fives (new [] { (p, end) }, false);
			Assert.That (fives.Select (f => f.Label), Is.EqualTo (new [] { "1 · 2 · 3 · 4 · 5", "1 · 2 · 3 · 4 · 6" }));
			Assert.That (fives [0].Minutes, Is.EqualTo ("5:00"));
			Assert.That (fives [1].Against, Is.EqualTo (1));
		}

		[Test]
		public void ClockConfiguredButNotReadCountsNoMinutes ()
		{
			var (p, pl) = Make ();
			foreach (var x in pl.Take (5))
				Lineups.Toggle (p, false, x, 10000);
			// Crono configurado, sin cambios de segundo leídos: no se cuenta tiempo de vídeo como minutos
			p.Scoreboard = new ScoreboardInfo { StartMs = 10000, Ticks = new List<int> () };
			Assert.That (MatchTime.ClockPending (p), Is.True);
			Assert.That (Lineups.Players (new [] { (p, 10000 + 300000) }, false), Is.Empty);
			Assert.That (Lineups.Fives (new [] { (p, 10000 + 300000) }, false), Is.Empty);
		}

		[Test]
		public void ClockReadingsDriveMinutes ()
		{
			var (p, pl) = Make ();
			foreach (var x in pl.Take (5))
				Lineups.Toggle (p, false, x, 10000);
			// El reloj del pabellón cuenta un segundo por cada cambio leído: 5 min de crono = 300 cambios
			p.Scoreboard = new ScoreboardInfo { StartMs = 10000, Ticks = Enumerable.Range (0, 300).Select (i => 10001 + 1000 * i).ToList () };
			Assert.That (MatchTime.ClockPending (p), Is.False);
			var rows = Lineups.Players (new [] { (p, 10000 + 300000) }, false);
			Assert.That (rows.Single (r => r.Label.StartsWith ("1 ·")).Minutes, Is.EqualTo ("5:00"));
		}

		[AvaloniaTest]
		public void CourtModeMarksChangesAndStatisticsShowMinutes ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-court-" + Guid.NewGuid ().ToString ("N"));
			try {
				var fake = new FakePlayer ();
				var projects = new ProjectsViewModel (new AppServices (dir),
					f => new MediaFile { FilePath = f, Duration = new Time (1500000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => fake);
				var vm = new MainWindowViewModel (projects, player);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				player.Position = 10000;
				vm.Periods.Items [0].Mark.Execute (null);
				var pv = vm.Players;
								Assert.That (pv.CourtWarning, "sin quinteto todavía");
				foreach (var c in pv.Chips.Take (5).ToList ())
					pv.ToggleCommand.Execute (pv.Chips.First (x => x.Player.ID == c.Player.ID));
				Assert.That (pv.CourtWarning, Is.False);
				Assert.That (pv.TargetText, Does.StartWith ("5/5 en pista"));
				// Cambio a los 5 minutos con «Marcar cambio»: sale el 5, entra el 6
				player.Position = 310000;
				pv.ToggleCommand.Execute (pv.Chips.First (x => x.Player.Number == 5));
				Assert.That (pv.Changing, "con cinco en pista un clic abre el cambio");
				pv.ToggleCommand.Execute (pv.BenchChips.First (x => x.Player.Number == 6));
				pv.ConfirmChangeCommand.Execute (null);
				// Al volver atrás en el vídeo, los botones muestran el quinteto de ese momento
				player.Position = 100000;
				Assert.That (pv.Chips.Where (x => x.IsOn).Select (x => x.Player.Number), Is.EquivalentTo (new [] { 1, 2, 3, 4, 5 }));
				player.Position = 400000;
				Assert.That (pv.Chips.Where (x => x.IsOn).Select (x => x.Player.Number), Is.EquivalentTo (new [] { 1, 2, 3, 4, 6 }));
				// Gol a favor con el 6 en pista
								var gol = vm.Tagging.Buttons.First (b => b.Name == Lineups.GOAL_FOR);
				gol.Tag.Execute (gol);
				Assert.That (vm.Timeline.Tracks.SelectMany (t => t.Events).Count (), Is.EqualTo (1), "los cambios no aparecen como eventos");
				player.Position = 610000;
				var st = vm.Statistics;
				st.Refresh ();
				Assert.That (st.HasLineups);
				var r6 = st.CourtRows.Single (r => r.Label.StartsWith ("6 ·"));
				Assert.That (r6.PlusMinus, Is.EqualTo ("+1"));
				Assert.That (st.CourtRows.Single (r => r.Label.StartsWith ("5 ·")).Minutes, Is.EqualTo ("5:00"));
				Assert.That (st.FiveRows.Count, Is.EqualTo (2));
				Assert.That (st.Rows.Sum (r => r.Count), Is.EqualTo (1), "los cambios no cuentan como eventos de juego");
				using (var ms = new MemoryStream ()) {
					st.SaveExcel (ms);
					ms.Position = 0;
					using var wb = new ClosedXML.Excel.XLWorkbook (ms);
					Assert.That (wb.Worksheets.Select (x => x.Name), Does.Contain ("Minutos").And.Contain ("Quintetos"));
				}
				// Se guarda y se recupera
				var re = new AppServices (dir).DB.GetProject (vm.Project.ID);
				Assert.That (Lineups.OnCourt (re, false, 400000).Select (x => x.Number), Is.EquivalentTo (new [] { 1, 2, 3, 4, 6 }));

				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots)) {
										Dispatcher.UIThread.RunJobs ();
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "en-pista.png"));
					vm.ShowSectionCommand.Execute (Section.Statistics);
					Dispatcher.UIThread.RunJobs ();
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "minutos.png"));
				}
			} finally {
				Directory.Delete (dir, true);
			}
		}

		[AvaloniaTest, CancelAfter (20000)]
		public void SwitchingProjectsInCourtModeDoesNotLoop ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-court2-" + Guid.NewGuid ().ToString ("N"));
			try {
				var projects = new ProjectsViewModel (new AppServices (dir),
					f => new MediaFile { FilePath = f, Duration = new Time (1500000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => new FakePlayer ());
				var vm = new MainWindowViewModel (projects, player);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = "/videos/a.mp4";
				projects.CreateCommand.Execute (null);
				vm.ShowSectionCommand.Execute (Section.Analysis);
								vm.Players.Visitor = true;
				vm.Statistics.LineupTeam = 1;
				Dispatcher.UIThread.RunJobs ();
				projects.VideoPath = "/videos/b.mp4";
				projects.CreateCommand.Execute (null);
				Dispatcher.UIThread.RunJobs ();
				Assert.That (vm.Statistics.LineupTeam, Is.EqualTo (0));
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}
	}
}
