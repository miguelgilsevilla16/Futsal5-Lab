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
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AnalizadorMatch.App;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Views;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>Fallos encontrados al revisar la app en Windows (20/12/2026).</summary>
	public class TestReviewWindows
	{
		string dir;

		[SetUp]
		public void SetUp () => dir = Path.Combine (Path.GetTempPath (), "am-rev-" + Guid.NewGuid ().ToString ("N"));

		[TearDown]
		public void TearDown ()
		{
			if (Directory.Exists (dir))
				Directory.Delete (dir, true);
		}

		ProjectsViewModel Projects () => new ProjectsViewModel (new AppServices (dir),
			p => new MediaFile { FilePath = p, Duration = new Time (60000), Fps = 25, HasVideo = true });

		[Test]
		public void SeasonAndCompetitionCanBeEditedOnAnExistingProject ()
		{
			var vm = Projects ();
			vm.VideoPath = "/videos/j12.mp4";
			vm.CreateCommand.Execute (null);
			vm.Selected = vm.Projects [0];
			Assert.That (vm.EditSeason, Is.Null.Or.Empty);
			vm.EditSeason = " 2026-27 ";
			vm.EditCompetition = "Liga";
			vm.SaveMatchCommand.Execute (null);
			Assert.That (vm.Error, Is.Null);

			var again = Projects ();
			Assert.That (again.Projects [0].Season, Is.EqualTo ("2026-27"), "se guarda recortado");
			Assert.That (again.Projects [0].Competition, Is.EqualTo ("Liga"));
			var season = new SeasonViewModel (again);
			Assert.That (season.Seasons, Is.EqualTo (new [] { "2026-27" }));
			Assert.That (season.HasMatches, Is.True);
		}

		[Test]
		public void SeasonWithoutDataExplainsWhatToDoAndHasNothingToExport ()
		{
			var vm = Projects ();
			vm.VideoPath = "/videos/j12.mp4";
			vm.CreateCommand.Execute (null);
			var season = new SeasonViewModel (vm);
			Assert.That (season.Seasons, Is.Empty);
			Assert.That (season.Summary, Does.Contain ("Proyectos"), "sin temporadas debe decir dónde rellenarla");
			Assert.That (season.HasMatches, Is.False, "Exportar Excel desactivado");
		}

		[Test]
		public void ProjectSummaryShowsVideoAndMissingSeason ()
		{
			var d = new ProjectDescription { MatchDate = new DateTime (2026, 11, 15, 12, 0, 0), Competition = "Liga" };
			Assert.That (MainWindowViewModel.Summary (d), Does.Contain ("Vídeo: —"), "sin vídeo no falla");
			d.FileSet = new MediaFileSet ();
			d.FileSet.Add (new MediaFile { FilePath = Path.Combine ("videos", "pilaristas.mp4") });
			var text = MainWindowViewModel.Summary (d);
			Assert.That (text, Does.Contain ("pilaristas.mp4"));
			Assert.That (text, Does.Contain ("Liga"));
			Assert.That (text, Does.Contain ("Temporada: sin rellenar"));
		}

		[AvaloniaTest]
		public void LeftPaneShowsTheOpenProjectInsteadOfThePlaceholder ()
		{
			var projects = Projects ();
			var vm = new MainWindowViewModel (projects);
			var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			Assert.That (w.FindControl<TextBlock> ("LeftPlaceholder").IsVisible, Is.True);
			projects.VideoPath = "/videos/j12.mp4";
			projects.CreateCommand.Execute (null);
			Dispatcher.UIThread.RunJobs ();
			Assert.That (w.FindControl<TextBlock> ("LeftPlaceholder").IsVisible, Is.False);
			Assert.That (vm.ProjectSummary, Does.Contain ("j12.mp4"));
		}

		// Teclado, lectores de pantalla y automatización marcan la pestaña sin clic: la sección debe seguirla.
		[AvaloniaTest]
		public void CheckingATabWithoutClickingSwitchesTheSection ()
		{
			var vm = new MainWindowViewModel ();
			var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			w.FindControl<RadioButton> ("TabSeason").IsChecked = true;
			Assert.That (vm.Section, Is.EqualTo (Section.Season));
			w.FindControl<RadioButton> ("TabAnalysis").IsChecked = true;
			Assert.That (vm.Section, Is.EqualTo (Section.Analysis));
			Assert.That (w.FindControl<Control> ("Workspace").IsVisible, Is.True);
		}

		// Con la ventana estrecha los botones del marcador pasan a otra línea en vez de quedar cortados.
		[AvaloniaTest]
		public void ScoreBarButtonsStayVisibleInANarrowWindow ()
		{
			var vm = new MainWindowViewModel ();
			var w = new MainWindow { DataContext = vm, Width = 1040, Height = 600 };
			w.Show ();
			vm.ShowSectionCommand.Execute (Section.Analysis);
			Dispatcher.UIThread.RunJobs ();
			var bar = w.FindControl<Border> ("ScoreBar");
			var panel = (Panel)bar.Child;
			foreach (var c in panel.Children.Where (c => c.IsVisible)) {
				var right = c.TranslatePoint (new Avalonia.Point (c.Bounds.Width, 0), bar)?.X ?? double.MaxValue;
				Assert.That (right, Is.LessThanOrEqualTo (bar.Bounds.Width + 0.5), c.GetType ().Name + " queda fuera de la barra");
			}
		}

		// MatchDate se guarda en UTC: en España un partido del 15/12 a las 00:00 es el 14/12 a las 23:00 UTC.
		[Test]
		public void ProjectListShowsTheMatchDateInLocalTime ()
		{
			var stored = new DateTime (2026, 12, 15, 0, 0, 0, DateTimeKind.Local).ToUniversalTime ();
			var text = Converters.LocalDate.Convert (stored, typeof (string), null, System.Globalization.CultureInfo.InvariantCulture);
			Assert.That (text, Is.EqualTo ("15/12/2026"));
		}
	}
}
