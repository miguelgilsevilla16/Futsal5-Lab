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
using AnalizadorMatch.App;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestProjects
	{
		string dir;

		[SetUp]
		public void SetUp () => dir = Path.Combine (Path.GetTempPath (), "am-app-" + Guid.NewGuid ().ToString ("N"));

		[TearDown]
		public void TearDown () => Directory.Delete (dir, true);

		static MediaFile FakeDiscover (string path) => new MediaFile { FilePath = path, Duration = new Time (60000), Fps = 25, HasVideo = true };

		// Probado en Windows (20/12/2026): la ventana se congelaba mientras se analizaba el vídeo
		[Test]
		public void CreatingAProjectAnalysesTheVideoWithoutBlockingTheWindow ()
		{
			var previous = ProjectsViewModel.Background;
			var gate = new System.Threading.ManualResetEventSlim ();
			try {
				ProjectsViewModel.Background = f => System.Threading.Tasks.Task.Run (f);
				var vm = new ProjectsViewModel (new AppServices (dir), p => { gate.Wait (5000); return FakeDiscover (p); });
				Project opened = null;
				vm.ProjectOpened += p => opened = p;
				vm.VideoPath = "/videos/lento.mp4";
				var run = vm.CreateCommand.ExecuteAsync (null);
				Assert.That (run.IsCompleted, Is.False, "vuelve enseguida al hilo de la interfaz");
				Assert.That (vm.Busy, Does.StartWith ("Analizando el vídeo"));
				Assert.That (vm.CreateCommand.CanExecute (null), Is.False, "no se puede pulsar dos veces");
				gate.Set ();
				Assert.That (run.Wait (5000), Is.True);
				Assert.That (vm.Busy, Is.Null);
				Assert.That (opened, Is.Not.Null);
				Assert.That (opened.Description.FileSet [0].FilePath, Is.EqualTo ("/videos/lento.mp4"));
			} finally {
				ProjectsViewModel.Background = previous;
			}
		}

		// Primera versión (22/12/2026): la lista y la temporada mostraban «(0-0)» en todos los partidos
		[Test]
		public void SavingAProjectStoresTheScoreForTheList ()
		{
			var vm = new ProjectsViewModel (new AppServices (dir), FakeDiscover);
			Project opened = null;
			vm.ProjectOpened += p => opened = p;
			vm.VideoPath = "/videos/j13.mp4";
			vm.CreateCommand.Execute (null);
			foreach (var n in new[] { "Gol a favor", "Gol a favor", "Gol en contra", "Tiro" })
				opened.Timeline.Add (new TimelineEvent { EventType = new AnalysisEventType { Name = n }, Start = new Time (1000), Stop = new Time (2000) });
			vm.Save (opened);
			vm.Refresh ();
			Assert.That ((vm.Projects [0].LocalGoals, vm.Projects [0].VisitorGoals), Is.EqualTo ((2, 1)));
			Assert.That (vm.Projects [0].Title, Does.Contain ("(2-1)"));
		}

		[Test]
		public void CreateListOpenAndDeleteProject ()
		{
			var vm = new ProjectsViewModel (new AppServices (dir), FakeDiscover);
			Assert.That (vm.Projects, Is.Empty);
			Assert.That (vm.DashboardNames, Is.Not.Empty, "default dashboard template");
			Assert.That (vm.TeamNames, Does.Contain ("Equipo local").And.Contain ("Equipo visitante"), "default teams, in Spanish");
			Assert.That (vm.CreateCommand.CanExecute (null), Is.False, "video required");

			Project opened = null;
			vm.ProjectOpened += p => opened = p;
			vm.VideoPath = "/videos/j12.mp4";
			vm.Competition = "Liga";
			vm.CreateCommand.Execute (null);
			Assert.That (vm.Error, Is.Null);
			Assert.That (opened, Is.Not.Null);
			Assert.That (opened.Description.FileSet [0].FilePath, Is.EqualTo ("/videos/j12.mp4"));
			Assert.That (opened.Dashboard, Is.Not.Null);
			Assert.That (vm.Projects.Count, Is.EqualTo (1));

			// Persistido en disco: otra instancia lo ve y lo abre
			var vm2 = new ProjectsViewModel (new AppServices (dir), FakeDiscover);
			Assert.That (vm2.Projects.Count, Is.EqualTo (1));
			Project reopened = null;
			vm2.ProjectOpened += p => reopened = p;
			vm2.Selected = vm2.Projects [0];
			vm2.OpenCommand.Execute (null);
			Assert.That (reopened.Description.Competition, Is.EqualTo ("Liga"));

			// Eliminar exige confirmación
			vm2.DeleteCommand.Execute (null);
			Assert.That (vm2.Projects.Count, Is.EqualTo (1));
			Assert.That (vm2.ConfirmDelete, Is.True);
			vm2.DeleteCommand.Execute (null);
			Assert.That (vm2.Projects, Is.Empty);
		}

		[Test]
		public void InvalidVideoShowsErrorAndCreatesNothing ()
		{
			var vm = new ProjectsViewModel (new AppServices (dir), p => throw new Exception ("formato no válido"));
			vm.VideoPath = "/x.txt";
			vm.CreateCommand.Execute (null);
			Assert.That (vm.Error, Does.Contain ("formato no válido"));
			Assert.That (vm.Projects, Is.Empty);
		}
	}
}

namespace Tests.App
{
	using Avalonia.Controls;
	using Avalonia.Headless;
	using Avalonia.Headless.NUnit;
	using Avalonia.Threading;
	using AnalizadorMatch.App.Views;

	public class TestProjectsUi
	{
		[AvaloniaTest]
		public void CreatingAProjectOpensItInAnalysis ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-ui-" + Guid.NewGuid ().ToString ("N"));
			try {
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = p, Duration = new Time (60000), Fps = 25, HasVideo = true });
				var vm = new MainWindowViewModel (projects);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				Assert.That (w.FindControl<Control> ("ProjectsPage").IsVisible, Is.True);
				projects.VideoPath = "/videos/futsal-j12.mp4";
				projects.Competition = "Liga";
				Dispatcher.UIThread.RunJobs ();
				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots))
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "proyectos.png"));
				var picker = System.Linq.Enumerable.First (System.Linq.Enumerable.OfType<CalendarDatePicker> (Avalonia.VisualTree.VisualExtensions.GetVisualDescendants (w)));
				Assert.That (DataValidationErrors.GetHasErrors (picker), Is.False, "date binding works");
				Assert.That (picker.SelectedDate, Is.EqualTo (DateTime.Today));
				projects.CreateCommand.Execute (null);
				Assert.That (vm.Section, Is.EqualTo (Section.Analysis));
				Assert.That (vm.HasProject, Is.True);
				Assert.That (w.Title, Does.Contain ("Liga"));
				Assert.That (vm.Tagging.Buttons, Is.Not.Empty);
				vm.Tagging.Buttons [0].Tag.Execute (vm.Tagging.Buttons [0]);
				Dispatcher.UIThread.RunJobs ();
				if (!string.IsNullOrEmpty (shots))
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "analisis.png"));
			} finally {
				Directory.Delete (dir, true);
			}
		}
	}
}
