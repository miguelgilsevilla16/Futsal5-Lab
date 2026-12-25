//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Futsal5Lab.App;
using Futsal5Lab.App.Storage;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.App.Views;
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestBackupAndEvolution
	{
		string root, data, copies;

		[SetUp]
		public void SetUp ()
		{
			root = Path.Combine (Path.GetTempPath (), "am-bk-" + Guid.NewGuid ().ToString ("N"));
			data = Path.Combine (root, "Futsal5Lab");
			copies = BackupService.DefaultDir (data);
		}

		[TearDown]
		public void TearDown () { if (Directory.Exists (root)) Directory.Delete (root, true); }

		Project AddMatch (AppServices s, string rival, DateTime date, params string [] events)
		{
			var p = new Project { Description = new ProjectDescription { LocalName = "Mi equipo", VisitorName = rival, MatchDate = date, Season = "2026/27" } };
			p.Description.FileSet = new MediaFileSet { new MediaFile { FilePath = "/v/x.mp4", Duration = new Time (600000), HasVideo = true } };
			int t = 1000;
			foreach (string e in events)
				p.Timeline.Add (new TimelineEvent { EventType = new AnalysisEventType { Name = e }, Start = new Time (t), Stop = new Time (t += 5000) });
			s.DB.AddProject (p);
			return p;
		}

		[Test]
		public void AutomaticBackupIsMadeWhenDueAndRestoreBringsDataBack ()
		{
			Assert.That (Futsal5Lab.App.App.PrepareData (data, DateTime.Now), Is.Null);
			Assert.That (Directory.Exists (copies), Is.False, "sin datos no hay copia");

			var s = new AppServices (data);
			var kept = AddMatch (s, "Rival A", DateTime.UtcNow, "Tiro");
			var team = s.AnalyzedTeams.Add ("Juvenil", null);
			Assert.That (Futsal5Lab.App.App.PrepareData (data, DateTime.Now), Is.Null);
			Assert.That (Futsal5Lab.App.App.PrepareData (data, DateTime.Now), Is.Null);
			Assert.That (BackupService.List (copies).Count, Is.EqualTo (1), "la segunda vez aún no toca");
			Assert.That (BackupService.IsDue (copies, 7, DateTime.Now.AddDays (7)), Is.True);
			Assert.That (BackupService.IsDue (copies, 0, DateTime.Now.AddDays (90)), Is.False, "desactivada");

			// Después de la copia: se borra un partido, se crea otro y se quita el equipo
			s.DB.RemoveProject (kept.ID);
			var later = AddMatch (s, "Rival B", DateTime.UtcNow);
			s.AnalyzedTeams.Remove (team.Id);
			BackupService.ScheduleRestore (data, BackupService.List (copies) [0].FullName);
			Assert.That (Futsal5Lab.App.App.PrepareData (data, DateTime.Now), Is.Null);

			var back = new AppServices (data);
			Assert.That (back.DB.GetAllProjects ().Select (d => d.ProjectID), Is.EqualTo (new [] { kept.ID }));
			Assert.That (back.DB.GetProject (kept.ID).Timeline.Count, Is.EqualTo (1));
			Assert.That (back.AnalyzedTeams.Get (team.Id)?.Name, Is.EqualTo ("Juvenil"));
			Assert.That (Directory.Exists (Path.Combine (data, "restaurando")), Is.False);
			// Lo que había antes de restaurar está en otra copia
			using var before = ZipFile.OpenRead (Directory.GetFiles (copies, BackupService.BEFORE_RESTORE + "*").Single ());
			Assert.That (before.Entries.Any (e => e.Name == later.ID.ToString ()));
		}

		[Test]
		public void DamagedOrForeignZipLeavesDataUntouchedAndOnlyLastCopiesAreKept ()
		{
			var s = new AppServices (data);
			var p = AddMatch (s, "Rival", DateTime.UtcNow);
			Directory.CreateDirectory (copies);
			string bad = Path.Combine (copies, "malo.zip"), evil = Path.Combine (copies, "fuera.zip");
			File.WriteAllText (bad, "no es un zip");
			using (var z = ZipFile.Open (evil, ZipArchiveMode.Create)) {
				z.CreateEntry ("db/x");
				z.CreateEntry ("../../fuera.txt");
			}
			foreach (string zip in new [] { bad, evil }) {
				BackupService.ScheduleRestore (data, zip);
				Assert.That (Futsal5Lab.App.App.PrepareData (data, DateTime.Now), Does.Contain ("siguen como estaban"));
				Assert.That (new AppServices (data).DB.GetAllProjects ().Single ().ProjectID, Is.EqualTo (p.ID));
			}
			Assert.That (File.Exists (Path.Combine (root, "fuera.txt")), Is.False);

			for (int i = 0; i < BackupService.KEEP + 3; i++)
				BackupService.Create (data, copies, new DateTime (2026, 1, 1 + i));
			var list = BackupService.List (copies);
			Assert.That (list.Count, Is.EqualTo (BackupService.KEEP));
			Assert.That (list [0].Name, Does.Contain ("2026-01-13"));
		}

		[Test]
		public void PreferencesBackUpNowAndRestoreAsksTwice ()
		{
			var s = new AppServices (data);
			AddMatch (s, "Rival", DateTime.UtcNow);
			var prefs = PreferencesViewModel.Load (data);
			bool restarted = false;
			var vm = new BackupViewModel (prefs) { Restart = () => restarted = true };
			Assert.That (vm.Frequency, Is.EqualTo (2), "cada semana por defecto");
			vm.Frequency = 1;
			vm.SetDir (Path.Combine (root, "otra"));
			Assert.That (PreferencesViewModel.Load (data).BackupEveryDays, Is.EqualTo (1));
			Assert.That (PreferencesViewModel.Load (data).BackupDir, Is.EqualTo (vm.Dir));
			vm.BackupNowCommand.Execute (null);
			Assert.That (vm.Items.Count, Is.EqualTo (1), vm.Status);
			vm.RestoreCommand.Execute (null);
			Assert.That (restarted, Is.False);
			vm.RestoreCommand.Execute (null);
			Assert.That (restarted, Is.True);
			Assert.That (BackupService.ApplyPendingRestore (data, DateTime.Now), Is.True);
		}

		[AvaloniaTest]
		public void SeasonComparesMatchesAndJoinsBothHalves ()
		{
			var s = new AppServices (data);
			var d0 = new DateTime (2026, 10, 3, 12, 0, 0, DateTimeKind.Utc);
			AddMatch (s, "Norte", d0, "Tiro", "Tiro a puerta", "Gol a favor", "Pérdida", "Córner");
			var first = AddMatch (s, "Sur", d0.AddDays (7), "Gol a favor", "Gol en contra", "Banda larga");
			var second = AddMatch (s, "Sur", d0.AddDays (7), "Gol a favor", "Gol a favor", "Pérdida", "Córner");
			first.Description.MatchPartner = second.ID;
			second.Description.MatchPartner = first.ID;
			s.DB.AddProject (first);
			s.DB.AddProject (second);
			AddMatch (s, "Este", d0.AddDays (14), "Pérdida", "Pérdida", "Gol en contra", "Personalizado");

			var projects = new ProjectsViewModel (s, f => new MediaFile { FilePath = f, Duration = new Time (600000), HasVideo = true });
			var vm = new MainWindowViewModel (projects);
			var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			vm.ShowSectionCommand.Execute (Section.Season);
			Dispatcher.UIThread.RunJobs ();
			var season = vm.Season;
			Assert.That (season.Bars.Select (b => (b.A, b.B)), Is.EqualTo (new (int, int?) [] { (1, 0), (3, 1), (0, 1) }), "goles a favor y en contra; las dos partes de Sur, juntas");
			season.Metric = season.Metrics.Single (m => m.Name == "Tiros");
			Assert.That (season.Bars.Select (b => b.A), Is.EqualTo (new [] { 3, 3, 0 }));
			season.Metric = season.Metrics.Single (m => m.Name == "ABP ofensivas");
			Assert.That (season.Bars.Select (b => b.A), Is.EqualTo (new [] { 1, 2, 0 }));
			Assert.That (season.Metrics.Any (m => m.Name == "Personalizado"));
			season.CompareMetric = season.CompareMetrics [0];
			Assert.That (season.Bars.All (b => b.B == null));
			var losses = season.EvolutionRows.Single (r => r.Name == "Pérdidas");
			Assert.That (losses.Values, Is.EqualTo (new [] { 1, 1, 2 }));
			Assert.That (losses.Average, Is.EqualTo (4 / 3.0).Within (0.001));

			using var ms = new MemoryStream ();
			season.SaveExcel (ms);
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			Assert.That (wb.Worksheet ("Evolución").Cell (2, 3).GetValue<int> (), Is.EqualTo (3));

			season.Metric = season.Metrics [0];
			season.CompareMetric = season.CompareMetrics [2];
			Dispatcher.UIThread.RunJobs ();
			string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
			if (!string.IsNullOrEmpty (shots))
				w.CaptureRenderedFrame ()?.Save (Path.Combine (shots, "evolucion.png"));
		}
	}
}
