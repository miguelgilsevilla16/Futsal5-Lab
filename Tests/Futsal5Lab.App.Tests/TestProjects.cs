//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Linq;
using System.IO;
using Futsal5Lab.App;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.Core.Store;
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

			// Ficha guardada sin resultado (versiones anteriores): se corrige al arrancar, sin abrir el partido
			foreach (var db in Directory.GetFiles (dir, "*", SearchOption.AllDirectories)
				.Where (f => System.Text.RegularExpressions.Regex.IsMatch (File.ReadAllText (f), "\"LocalGoals\":\\s*2")))
				File.WriteAllText (db, System.Text.RegularExpressions.Regex.Replace (System.Text.RegularExpressions.Regex.Replace (File.ReadAllText (db),
					"\"LocalGoals\":(\\s*)2", "\"LocalGoals\":${1}0"), "\"VisitorGoals\":(\\s*)1", "\"VisitorGoals\":${1}0"));
			Assert.That (new AppServices (dir).DB.GetAllProjects () [0].LocalGoals, Is.EqualTo (0), "ficha desfasada");
			var later = new ProjectsViewModel (new AppServices (dir), FakeDiscover);
			Assert.That (later.Projects [0].Title, Does.Contain ("(2-1)"));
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
		// Primera versión: llevar un partido a otro ordenador (sin el vídeo) y volver a enlazar el vídeo
		[Test]
		public void MatchesAreExportedImportedAndTheVideoRelinked ()
		{
			var exists = ProjectsViewModel.VideoExists;
			ProjectsViewModel.VideoExists = File.Exists;
			try {
				ExportImportAndRelink ();
			} finally {
				ProjectsViewModel.VideoExists = exists;
			}
		}

		[Test]
		public void SavingShowsTheSavedNoticeWithTheTime ()
		{
			var projects = new ProjectsViewModel (new AppServices (dir), FakeDiscover);
			var main = new MainWindowViewModel (projects, null) { Now = () => new DateTime (2026, 12, 22, 18, 5, 0) };
			Assert.That (main.SavedNotice, Is.Null);
			Project opened = null;
			projects.ProjectOpened += p => opened = p;
			projects.VideoPath = "/videos/j1.mp4";
			projects.CreateCommand.Execute (null);
			projects.Save (opened);
			Assert.That (main.SavedNotice, Is.EqualTo ("✓ Guardado 18:05"));
		}

		[Test]
		public void DeletingTheOpenProjectClosesIt ()
		{
			var projects = new ProjectsViewModel (new AppServices (dir), FakeDiscover);
			var main = new MainWindowViewModel (projects, null);
			projects.VideoPath = "/videos/j1.mp4";
			projects.CreateCommand.Execute (null);
			Assert.That (main.HasProject, Is.True);
			projects.Selected = projects.Projects [0];
			projects.DeleteCommand.Execute (null);
			projects.DeleteCommand.Execute (null);
			Assert.That (projects.Projects, Is.Empty);
			Assert.That (main.HasProject, Is.False, "antes seguía abierto y un cambio lo volvía a guardar");
			Assert.That (main.Project, Is.Null);
			Assert.That (main.Tagging, Is.Null);
			Assert.That (main.WindowTitle, Is.EqualTo ("Futsal5 Lab"));
		}

		void ExportImportAndRelink ()
		{
			Directory.CreateDirectory (dir);
			string video = Path.Combine (dir, "partido.mp4");
			File.WriteAllText (video, "x");
			var vm = new ProjectsViewModel (new AppServices (Path.Combine (dir, "a")), FakeDiscover);
			vm.VideoPath = video;
			vm.CreateCommand.Execute (null);
			vm.Refresh ();
			vm.Selected = vm.Projects [0];
			Assert.That (vm.SelectedVideoMissing, Is.False);
			Assert.That (vm.ExportFileName, Does.EndWith (".f5l"));

			// Exportar e importar en «otro ordenador», con el vídeo copiado junto al fichero
			string outDir = Path.Combine (dir, "usb");
			Directory.CreateDirectory (outDir);
			string f5l = Path.Combine (outDir, "partido.f5l");
			vm.ExportTo (f5l);
			Assert.That (vm.ListMessage, Does.StartWith ("Exportado"));
			File.Copy (video, Path.Combine (outDir, "partido.mp4"));
			File.Delete (video);
			var other = new ProjectsViewModel (new AppServices (Path.Combine (dir, "b")), FakeDiscover);
			other.ImportFrom (f5l);
			Assert.That (other.Projects.Count, Is.EqualTo (1));
			Assert.That (other.SelectedVideo, Is.EqualTo (Path.Combine (outDir, "partido.mp4")), "vídeo encontrado junto al fichero");
			Assert.That (other.ListMessage, Is.EqualTo ("Importado."));

			// Importarlo otra vez entra como copia, sin pisar el que había
			other.ImportFrom (f5l);
			Assert.That (other.Projects.Count, Is.EqualTo (2));
			Assert.That (other.ListMessage, Does.Contain ("copia"));

			// En el ordenador original el vídeo ya no está: no se abre y se puede buscar
			vm.Refresh ();
			vm.Selected = vm.Projects [0];
			Assert.That (vm.SelectedVideoMissing, Is.True);
			Project opened = null;
			vm.ProjectOpened += p => opened = p;
			vm.OpenCommand.Execute (null);
			Assert.That (opened, Is.Null);
			Assert.That (vm.ListMessage, Does.Contain ("Buscar vídeo"));
			vm.Relink (Path.Combine (outDir, "partido.mp4"));
			Assert.That (vm.SelectedVideoMissing, Is.False);
			vm.OpenCommand.Execute (null);
			Assert.That (opened, Is.Not.Null);

			// Un proyecto de LongoMatch (.lgm, con sus nombres de tipo) también se importa; un fichero cualquiera no
			string lgm = Path.Combine (outDir, "viejo.lgm");
			File.WriteAllText (lgm, File.ReadAllText (f5l).Replace ("Futsal5Lab.", "LongoMatch."));
			other.ImportFrom (lgm);
			Assert.That (other.Projects.Count, Is.EqualTo (3));
			string junk = Path.Combine (outDir, "nota.f5l");
			File.WriteAllText (junk, "hola");
			other.ImportFrom (junk);
			Assert.That (other.ListMessage, Does.Contain ("no es un partido válido"));
			Assert.That (other.Projects.Count, Is.EqualTo (3));
		}
	}
}

namespace Tests.App
{
	using Avalonia.Controls;
	using Avalonia.Headless;
	using Avalonia.Headless.NUnit;
	using Avalonia.Threading;
	using Futsal5Lab.App.Views;

	public class TestProjectsUi
	{
		static T Named<T> (Control root, string name) where T : Control =>
			System.Linq.Enumerable.First (System.Linq.Enumerable.OfType<T> (Avalonia.VisualTree.VisualExtensions.GetVisualDescendants (root)), c => c.Name == name);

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
				// Arranca en Inicio: logo, accesos y sin partidos todavía
				Assert.That (w.FindControl<Control> ("HomePage").IsVisible, Is.True);
				Assert.That (w.FindControl<Control> ("ProjectsPage").IsVisible, Is.False);
				Assert.That (vm.HasRecentProjects, Is.False);
				if (!string.IsNullOrEmpty (Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR")))
					w.CaptureRenderedFrame ().Save (Path.Combine (Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR"), "inicio-vacio.png"));
				Named<Button> (w, "HomeNewButton").Command.Execute (Section.Projects);
				Dispatcher.UIThread.RunJobs ();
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
				Assert.That (w.FindControl<TextBlock> ("SavedText").IsVisible, Is.True, "aviso «Guardado» tras etiquetar");

				// En Proyectos: exportar e importar a la vista; «Buscar vídeo…» solo si falta el vídeo
				vm.ShowSectionCommand.Execute (Section.Projects);
				projects.Selected = projects.Projects [0];
				Dispatcher.UIThread.RunJobs ();
				Assert.That (Named<Button> (w, "ExportButton").IsEffectivelyEnabled, Is.True);
				Assert.That (Named<Button> (w, "ImportButton").IsVisible, Is.True);
				Assert.That (Named<Button> (w, "RelinkButton").IsVisible, Is.False);
				var exists = ProjectsViewModel.VideoExists;
				try {
					ProjectsViewModel.VideoExists = f => false;
					projects.Selected = null;
					projects.Selected = projects.Projects [0];
					projects.OpenCommand.Execute (null);
					Dispatcher.UIThread.RunJobs ();
					Assert.That (Named<Button> (w, "RelinkButton").IsVisible, Is.True);
					Assert.That (Named<TextBlock> (w, "ListMessageText").IsVisible, Is.True);
					if (!string.IsNullOrEmpty (shots))
						w.CaptureRenderedFrame ().Save (Path.Combine (shots, "proyectos-sin-video.png"));
				} finally {
					ProjectsViewModel.VideoExists = exists;
				}

				// Inicio muestra el partido entre los últimos y lo abre con un clic
				vm.ShowSectionCommand.Execute (Section.Home);
				Dispatcher.UIThread.RunJobs ();
				Assert.That (vm.RecentProjects.Count, Is.EqualTo (1));
				Assert.That (Named<ItemsControl> (w, "RecentList").ItemCount, Is.EqualTo (1));
				if (!string.IsNullOrEmpty (shots))
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "inicio.png"));
				vm.OpenRecentCommand.Execute (vm.RecentProjects [0]);
				Assert.That (vm.Section, Is.EqualTo (Section.Analysis));
			} finally {
				Directory.Delete (dir, true);
			}
		}
	
	}
}
