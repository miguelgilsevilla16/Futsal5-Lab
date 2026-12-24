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
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Futsal5Lab.App;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.App.Views;
using Futsal5Lab.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>«Mis equipos»: partidos, temporadas y estadísticas separados por equipo analizado.</summary>
	[TestFixture]
	public class TestMyTeams
	{
		string dir;

		[SetUp]
		public void SetUp () => dir = Path.Combine (Path.GetTempPath (), "am-mt-" + Guid.NewGuid ().ToString ("N"));

		[TearDown]
		public void TearDown () { if (Directory.Exists (dir)) Directory.Delete (dir, true); }

		static MediaFile Fake (string p) => new MediaFile { FilePath = p, Duration = new Time (60000), Fps = 25, HasVideo = true };

		ProjectsViewModel OldMatches (int n, string local = "CD Futsal", string season = "2025-26")
		{
			var projects = new ProjectsViewModel (new AppServices (dir), Fake);
			for (int i = 0; i < n; i++) {
				projects.VideoPath = "/videos/p" + i + ".mp4";
				projects.Season = season;
				projects.CreateCommand.Execute (null);
				var p = projects.Services.DB.GetProject (projects.Services.DB.GetAllProjects ().OrderByDescending (d => d.LastModified).First ().ProjectID);
				p.Description.LocalName = local;
				projects.Services.DB.AddProject (p);
			}
			return projects;
		}

		[Test]
		public void OldMatchesGoToAFirstTeamNamedAfterTheLocalTeam ()
		{
			OldMatches (2);
			var services = new AppServices (dir);
			var before = services.DB.GetAllProjects ().ToDictionary (d => d.ProjectID, d => d.LastModified);
			var teams = new MyTeamsViewModel (services);
			Assert.That (teams.Cards.Select (c => c.Name), Is.EqualTo (new [] { "CD Futsal" }));
			Assert.That (teams.Cards [0].Matches, Is.EqualTo (2));
			Assert.That (teams.Cards [0].Summary, Does.Contain ("2 partidos").And.Contain ("2025-26"));
			var after = new AppServices (dir).DB.GetAllProjects ();
			Assert.That (after.All (d => d.AnalyzedTeam == teams.Cards [0].Team.Id), "todos los partidos quedan en el equipo");
			Assert.That (after.All (d => d.LastModified == before [d.ProjectID]), "sin cambiar la fecha de modificación");
			// Al volver a abrir no se crea otro equipo
			Assert.That (new MyTeamsViewModel (new AppServices (dir)).Cards.Count, Is.EqualTo (1));
		}

		[Test]
		public void EachTeamSeesOnlyItsMatchesAndSeasons ()
		{
			var projects = OldMatches (2);
			var main = new MainWindowViewModel (new ProjectsViewModel (new AppServices (dir), Fake)) { RequireTeam = true };
			var teams = main.MyTeams;
			var senior = teams.Cards.Single ();

			// Nuevo equipo con su plantilla de jugadores
			teams.NewName = "Juvenil A";
			Assert.That (teams.NewRoster, Is.EqualTo (MyTeamsViewModel.NEW_ROSTER));
			teams.CreateCommand.Execute (null);
			Assert.That (teams.Cards.Select (c => c.Name), Is.EqualTo (new [] { "CD Futsal", "Juvenil A" }));
			Assert.That (main.Projects.Services.Teams.TemplatesNames, Does.Contain ("Juvenil A"));
			Assert.That (main.Teams.Names, Does.Contain ("Juvenil A"), "se ve en Plantillas");
			teams.NewName = "juvenil a";
			teams.CreateCommand.Execute (null);
			Assert.That (teams.Message, Does.Contain ("Ya hay un equipo"));

			// Sin entrar en un equipo no se sale de «Mis equipos»
			main.Section = Section.MyTeams;
			main.ShowSectionCommand.Execute (Section.Projects);
			Assert.That (main.Section, Is.EqualTo (Section.MyTeams));

			// Juvenil: sin partidos; el nuevo partido es suyo y lleva su plantilla de local
			var juvenil = teams.Cards.Single (c => c.Name == "Juvenil A");
			teams.EnterCommand.Execute (juvenil);
			Assert.That (main.Section, Is.EqualTo (Section.Projects));
			Assert.That (main.ActiveTeamName, Is.EqualTo ("Juvenil A"));
			Assert.That (main.Projects.Projects, Is.Empty);
			Assert.That (main.Projects.HomeTeam, Is.EqualTo ("Juvenil A"));
			main.Projects.VideoPath = "/videos/juvenil.mp4";
			main.Projects.Season = "2026-27";
			main.Projects.CreateCommand.Execute (null);
			Assert.That (main.Project.Description.AnalyzedTeam, Is.EqualTo (juvenil.Team.Id));
			Assert.That (main.Projects.Projects.Count, Is.EqualTo (1));
			main.Season.Reload ();
			Assert.That (main.Season.Seasons, Is.EqualTo (new [] { "2026-27" }), "solo las temporadas del equipo");

			// Al cambiar a otro equipo se cierra el partido abierto del anterior y se ven los suyos
			main.ShowSectionCommand.Execute (Section.MyTeams);
			teams.EnterCommand.Execute (teams.Cards.Single (c => c.Name == "CD Futsal"));
			Assert.That (main.Project, Is.Null);
			Assert.That (main.Projects.Projects.Count, Is.EqualTo (2));
			Assert.That (main.Season.Seasons, Is.EqualTo (new [] { "2025-26" }));
			Assert.That (main.Projects.HomeTeam, Is.EqualTo ("Equipo local"), "sin plantilla propia, la genérica; no la de otro equipo");
			Assert.That (teams.Cards.Single (c => c.Name == "Juvenil A").Matches, Is.EqualTo (1));
		}

		[Test]
		public void TeamsAreRenamedAndOnlyEmptyOnesDeleted ()
		{
			OldMatches (1);
			var teams = new MyTeamsViewModel (new AppServices (dir));
			teams.NewName = "Femenino";
			teams.CreateCommand.Execute (null);
			var full = teams.Cards.Single (c => c.Name == "CD Futsal");
			teams.DeleteCommand.Execute (full);
			Assert.That (teams.Message, Does.Contain ("tiene 1 partido"));
			Assert.That (teams.Cards.Count, Is.EqualTo (2));

			var empty = teams.Cards.Single (c => c.Name == "Femenino");
			Assert.That (teams.Rename (empty, "CD Futsal"), Does.Contain ("Ya hay"));
			Assert.That (teams.Rename (empty, "Femenino A"), Is.Null);
			empty = teams.Cards.Single (c => c.Name == "Femenino A");
			teams.DeleteCommand.Execute (empty);
			Assert.That (empty.ConfirmDelete, Is.True, "primero pide confirmación");
			teams.DeleteCommand.Execute (empty);
			Assert.That (teams.Cards.Select (c => c.Name), Is.EqualTo (new [] { "CD Futsal" }));
			Assert.That (new AppServices (dir).AnalyzedTeams.All.Count, Is.EqualTo (1), "guardado en disco");
		}

		[Test]
		public void ImportedMatchesGoToTheActiveTeam ()
		{
			var projects = OldMatches (1);
			string f5l = Path.Combine (dir, "x.f5l");
			projects.Refresh ();
			projects.Selected = projects.Projects [0];
			projects.ExportTo (f5l);
			var main = new MainWindowViewModel (new ProjectsViewModel (new AppServices (dir), Fake)) { RequireTeam = true };
			main.MyTeams.NewName = "Otro";
			main.MyTeams.CreateCommand.Execute (null);
			main.MyTeams.EnterCommand.Execute (main.MyTeams.Cards.Single (c => c.Name == "Otro"));
			main.Projects.ImportFrom (f5l);
			Assert.That (main.Projects.Projects.Count, Is.EqualTo (1));
			Assert.That (main.Projects.Projects [0].AnalyzedTeam, Is.EqualTo (main.Projects.ActiveTeam.Id));
		}

		[AvaloniaTest]
		public void TheAppOpensOnMyTeamsAndEntersATeam ()
		{
			OldMatches (2);
			var vm = new MainWindowViewModel (new ProjectsViewModel (new AppServices (dir), Fake)) { RequireTeam = true };
			vm.MyTeams.NewName = "Juvenil A";
			vm.MyTeams.CreateCommand.Execute (null);
			vm.Section = Section.MyTeams;
			var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			Dispatcher.UIThread.RunJobs ();
			Assert.That (w.FindControl<Control> ("MyTeamsPage").IsVisible, Is.True);
			Assert.That (w.FindControl<Control> ("Tabs").IsVisible, Is.False, "sin pestañas hasta entrar en un equipo");
			var cards = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants (w).OfType<ItemsControl> ().First (c => c.Name == "TeamCards");
			Assert.That (cards.ItemCount, Is.EqualTo (2));
			AssertReadableButtons (w);
			string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
			if (!string.IsNullOrEmpty (shots))
				w.CaptureRenderedFrame ().Save (Path.Combine (shots, "mis-equipos.png"));

			var enter = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants (w).OfType<Button> ().First (b => b.Name == "EnterTeamButton");
			enter.Command.Execute (enter.CommandParameter);
			Dispatcher.UIThread.RunJobs ();
			Assert.That (w.FindControl<Control> ("ProjectsPage").IsVisible, Is.True);
			Assert.That (w.FindControl<Control> ("Tabs").IsVisible, Is.True);
			Assert.That (w.FindControl<Button> ("ActiveTeamButton").IsVisible, Is.True);
			Assert.That (w.FindControl<RadioButton> ("TabTeams").Content, Is.EqualTo ("Plantillas"));
			AssertReadableButtons (w);
			if (!string.IsNullOrEmpty (shots))
				w.CaptureRenderedFrame ().Save (Path.Combine (shots, "equipo-dentro.png"));
			w.Close ();
		}
	
		[Test]
		public void RenamingOrDeletingTheActiveTeamUpdatesTheHeader ()
		{
			var main = new MainWindowViewModel (new ProjectsViewModel (new AppServices (dir), Fake)) { RequireTeam = true };
			main.MyTeams.NewName = "Cadete";
			main.MyTeams.CreateCommand.Execute (null);
			main.MyTeams.EnterCommand.Execute (main.MyTeams.Cards.Single ());
			Assert.That (main.ActiveTeamName, Is.EqualTo ("Cadete"));
			main.ShowSectionCommand.Execute (Section.MyTeams);
			main.MyTeams.Rename (main.MyTeams.Cards.Single (), "Cadete B");
			Assert.That (main.ActiveTeamName, Is.EqualTo ("Cadete B"));
			var card = main.MyTeams.Cards.Single ();
			main.MyTeams.DeleteCommand.Execute (card);
			main.MyTeams.DeleteCommand.Execute (card);
			Assert.That (main.HasActiveTeam, Is.False, "ya no se está en un equipo eliminado");
			main.ShowSectionCommand.Execute (Section.Projects);
			Assert.That (main.Section, Is.EqualTo (Section.MyTeams), "Ctrl+1 no entra en un equipo que ya no existe");
		}

		// Un lector de pantalla no debe anunciar ningún botón como «Avalonia.Controls…»
		static void AssertReadableButtons (Window w)
		{
			var bad = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants (w).OfType<Button> ().Where (b => b.IsEffectivelyVisible && b.Name?.StartsWith ("PART_") != true) // PART_: piezas internas de Avalonia
				.Select (b => (b, Name: Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement (b).GetName ()))
				.Where (x => string.IsNullOrWhiteSpace (x.Name) || x.Name.StartsWith ("Avalonia."))
				.Select (x => (x.b.Name ?? "?") + " → «" + x.Name + "»").ToList ();
			Assert.That (bad, Is.Empty, string.Join ("\n", bad));
		}
	}
}
