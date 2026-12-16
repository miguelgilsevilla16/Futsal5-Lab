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
using Avalonia.Headless.NUnit;
using AnalizadorMatch.App;
using System.Linq;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestMatchTime
	{
		static Project Make (int videoPart = 0, int minutes = 20) => new Project {
			Description = new ProjectDescription { VideoPart = videoPart, PeriodMinutes = minutes },
			Periods = new List<Period> (), Timers = new List<Timer> ()
		};

		static void Mark (Project p, string name, int start, int? stop = null) =>
			p.Periods.Add (new Period { Name = name, Nodes = new List<TimeNode> { new TimeNode { Name = name, Start = new Time (start), Stop = stop.HasValue ? new Time (stop.Value) : null } } });

		[Test]
		public void MinuteCountsUpFromZeroToFortyAcrossBothHalves ()
		{
			var p = Make ();
			Mark (p, "1", 10000, 10000 + 20 * 60000);
			Mark (p, "2", 2000000);
			Assert.That (MatchTime.Minute (p, 5000), Is.EqualTo (""), "antes del inicio");
			Assert.That (MatchTime.Minute (p, 10000 + 75000), Is.EqualTo ("01:15"));
			Assert.That (MatchTime.Minute (p, 2000000 + 3 * 60000 + 15000), Is.EqualTo ("23:15"), "2ª parte: 20 + 3:15");
			Assert.That (MatchTime.At (p, 2000000 + 1000).Period, Is.EqualTo (2));
		}

		[Test]
		public void SecondHalfVideoStartsAtMinuteTwenty ()
		{
			// Proyecto con solo la 2ª parte, inicio detectado en el marcador y cambios de segundo leídos
			var p = Make (videoPart: 2);
			p.Scoreboard = new ScoreboardInfo { StartMs = 50000, Ticks = Enumerable.Range (0, 300).Select (i => 51000 + 1000 * i).ToList () };
			Assert.That (MatchTime.FirstPeriod (p), Is.EqualTo (2));
			Assert.That (MatchTime.Minute (p, 50000 + 90500), Is.EqualTo ("21:30"));
		}

		[Test]
		public void PeriodLengthIsConfigurable ()
		{
			var p = Make (minutes: 25);
			Mark (p, "1", 0, 25 * 60000);
			Mark (p, "2", 30 * 60000);
			Assert.That (MatchTime.PeriodMs (p), Is.EqualTo (25 * 60000));
			Assert.That (MatchTime.Minute (p, 30 * 60000 + 60000), Is.EqualTo ("26:00"));
			Assert.That (MatchTime.Minute (p, 26 * 60000), Is.EqualTo ("25:00"), "tras el final de la 1ª parte se queda en 25:00");
		}

		[Test]
		public void StopsArePausedInTheMinute ()
		{
			var p = Make ();
			Mark (p, "1", 0);
			p.Timers.Add (new Timer { Name = MatchTime.STOPS, Nodes = new List<TimeNode> { new TimeNode { Start = new Time (60000), Stop = new Time (90000) } } });
			Assert.That (MatchTime.Minute (p, 120000), Is.EqualTo ("01:30"));
		}

		[AvaloniaTest]
		public void TwoVideosOfOneMatchGiveWholeMatchStatistics ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-mt-" + Guid.NewGuid ().ToString ("N"));
			try {
				var projects = new ProjectsViewModel (new AppServices (dir),
					f => new MediaFile { FilePath = f, Duration = new Time (1500000), Fps = 25, HasVideo = true });
				Project first = null, second = null;
				projects.ProjectOpened += p => { if (first == null) first = p; else second = p; };
				// 1ª parte
				projects.VideoPath = "/videos/primera.mp4";
				projects.VideoPart = 1;
				projects.CreateCommand.Execute (null);
				// 2ª parte, unida a la 1ª al crearla
				projects.VideoPath = "/videos/segunda.mp4";
				projects.VideoPart = 2;
				projects.NewPartner = projects.NewPartnerChoices.Single (o => o.ID == first.ID);
				projects.CreateCommand.Execute (null);

				var db = new AppServices (dir).DB;
				first = db.GetProject (first.ID);
				second = db.GetProject (second.ID);
				Assert.That (first.Description.MatchPartner, Is.EqualTo (second.ID), "unión en los dos sentidos");
				Assert.That (second.Description.MatchPartner, Is.EqualTo (first.ID));
				Assert.That (projects.Partner (second).ID, Is.EqualTo (first.ID));

				// Un gol en cada vídeo, con su parte marcada
				void Goal (Project p, string period, int start, int at)
				{
					Mark (p, period, start);
					var type = p.Dashboard.List.OfType<AnalizadorMatch.Core.Store.AnalysisEventButton> ().First (b => b.EventType.Name == "Gol a favor").EventType;
					p.AddEvent (type, new Time (at - 5000), new Time (at + 5000), new Time (at), null, null, null, true);
				}
				Goal (first, "1", 10000, 10000 + 5 * 60000);
				Goal (second, "2", 20000, 20000 + 3 * 60000 + 15000);
				Assert.That (MatchTime.Minute (second, second.Timeline [0]), Is.EqualTo ("23:15"));

				var stats = new StatisticsViewModel (second, new List<TagButtonViewModel> (), first);
				Assert.That (stats.HasPartner && stats.WholeMatch);
				Assert.That (stats.PeriodRows.Select (r => r.Name), Is.EqualTo (new [] { "1ª parte", "2ª parte" }));
				Assert.That (stats.PeriodRows.Sum (r => r.Events), Is.EqualTo (2));
				stats.WholeMatch = false;
				Assert.That (stats.PeriodRows.Select (r => r.Name), Is.EqualTo (new [] { "2ª parte" }), "solo este vídeo");
				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots)) {
					projects.Refresh ();
					var w = new AnalizadorMatch.App.Views.MainWindow { DataContext = new MainWindowViewModel (projects), Width = 1366, Height = 768 };
					w.Show ();
					projects.Selected = projects.Projects.First (d => d.ProjectID == second.ID);
					projects.VideoPart = 2;
					Avalonia.Threading.Dispatcher.UIThread.RunJobs ();
					Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame (w).Save (Path.Combine (shots, "proyectos-partido.png"));
				}
				using var ms = new MemoryStream ();
				stats.WholeMatch = true;
				stats.SaveExcel (ms);
				Assert.That (ms.Length, Is.GreaterThan (0));
			} finally {
				Directory.Delete (dir, true);
			}
		}

		[AvaloniaTest]
		public void ScoreBarShowsTeamCrests ()
		{
			var p = Make ();
			using var bmp = new SkiaSharp.SKBitmap (64, 64);
			p.LocalTeamTemplate = new AnalizadorMatch.Core.Store.Templates.Team { TeamName = "A", Shield = new AnalizadorMatch.Core.Common.Image (bmp.Copy ()) };
			p.VisitorTeamTemplate = new AnalizadorMatch.Core.Store.Templates.Team { TeamName = "B", Shield = null };
			p.Timeline = new List<TimelineEvent> ();
			var c = new MatchClockViewModel (p, () => 0, () => { });
			Assert.That (c.LocalShield, Is.Not.Null);
			Assert.That (c.LocalShield.PixelSize.Width, Is.EqualTo (64));
			Assert.That (c.VisitorShield, Is.Null);
		}
	}
}
