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
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Futsal5Lab.App;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.App.Views;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Core.Store.Templates;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>Mejoras de uso: guía de preparación, botones por fases, quinteto plegable, aviso al etiquetar, atajos y nombres accesibles.</summary>
	public class TestUsability
	{
		string dir;
		MainWindowViewModel vm;
		MainWindow w;
		FakePlayer fake;
		PlayerViewModel player;

		[SetUp]
		public void SetUp () => dir = Path.Combine (Path.GetTempPath (), "am-ux-" + Guid.NewGuid ().ToString ("N"));

		[TearDown]
		public void TearDown ()
		{
			if (Directory.Exists (dir))
				Directory.Delete (dir, true);
		}

		void Open ()
		{
			fake = new FakePlayer ();
			var projects = new ProjectsViewModel (new AppServices (dir), p => new MediaFile { FilePath = p, Duration = new Time (2400000), Fps = 25, HasVideo = true });
			player = new PlayerViewModel (() => fake);
			vm = new MainWindowViewModel (projects, player);
			w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			projects.VideoPath = "/videos/partido.mp4";
			projects.CreateCommand.Execute (null);
			Dispatcher.UIThread.RunJobs ();
		}

		// Probado en Windows (22/12/2026): en el nombre de una plantilla nueva no se podía borrar con Retroceso
		[AvaloniaTest]
		public void EditingKeysWorkInsideTextBoxesInEverySection ()
		{
			Open ();
			foreach (var section in new [] { Section.Teams, Section.Analysis, Section.Projects }) {
				vm.Section = section;
				Dispatcher.UIThread.RunJobs ();
				var box = new TextBox ();
				((Panel)w.Content).Children.Add (box);
				box.Focus ();
				Dispatcher.UIThread.RunJobs ();
				w.KeyTextInput ("Mi plantilla");
				Dispatcher.UIThread.RunJobs ();
				w.KeyPress (Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
				w.KeyPress (Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
				w.KeyPress (Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
				w.KeyPress (Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
				w.KeyTextInput (" ");
				Dispatcher.UIThread.RunJobs ();
				Assert.That (box.Text, Is.EqualTo ("Mi plantil "), section + ": Retroceso, flecha, Supr y espacio editan el texto");
				Assert.That (fake.Playing, Is.False, section + ": el espacio no reproduce");
				((Panel)w.Content).Children.Remove (box);
			}
		}

		[AvaloniaTest]
		public void DisciplineKeysTagCards ()
		{
			Open ();
			vm.Section = Section.Analysis;
			Dispatcher.UIThread.RunJobs ();
			int n = vm.Project.Timeline.Count;
			w.KeyPressQwerty (PhysicalKey.M, RawInputModifiers.None);
			Dispatcher.UIThread.RunJobs ();
			Assert.That (vm.Project.Timeline.Count, Is.EqualTo (n + 1), "M etiqueta la roja");
			Assert.That (vm.Project.Timeline.Last ().EventType.Name, Is.EqualTo ("Roja"));
		}

		// Probado en Windows (20/12/2026): el vídeo empezó a reproducirse solo
		[AvaloniaTest]
		public void PlayerKeysOnlyActInAnalysisAndNotWhileTyping ()
		{
			Open ();
			vm.Section = Section.Analysis;
			Dispatcher.UIThread.RunJobs ();
			void Space () { w.KeyPress (Key.Space, RawInputModifiers.None, PhysicalKey.Space, " "); Dispatcher.UIThread.RunJobs (); }
			void Enter () { w.KeyPress (Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); Dispatcher.UIThread.RunJobs (); }

			Space ();
			Assert.That (fake.Playing, Is.True, "en Análisis, Espacio reproduce");
			Space ();
			Assert.That (fake.Playing, Is.False);

			vm.Section = Section.Statistics;
			Dispatcher.UIThread.RunJobs ();
			Space ();
			Assert.That (fake.Playing, Is.False, "en otra pestaña el vídeo no se ve: no arranca");

			// Intro en un campo de texto no reproduce el evento seleccionado
			vm.Section = Section.Analysis;
			var b = vm.Tagging.Buttons.First (x => x.Name == "Tiro a puerta");
			vm.Prefs.AskZone = false;
			b.Tag.Execute (b);
			vm.Timeline.Selected = vm.Tagging.LastAdded;
			Dispatcher.UIThread.RunJobs ();
			var box = new TextBox ();
			((Panel)w.Content).Children.Add (box);
			box.Focus ();
			Dispatcher.UIThread.RunJobs ();
			Enter ();
			Assert.That (fake.Playing, Is.False, "Intro es del campo de texto");
			((Panel)w.Content).Children.Remove (box);
			w.Focus ();
			Dispatcher.UIThread.RunJobs ();
			Enter ();
			Assert.That (fake.Playing, Is.True, "fuera del texto, Intro reproduce el evento");
		}

		[AvaloniaTest]
		public void SetupGuideTicksEachStepAndDisappears ()
		{
			Open ();
			Assert.That (vm.SetupVisible, Is.True);
			Assert.That (vm.SetupSteps.Select (s => s.Done), Is.EqualTo (new [] { false, false, false }));
			Assert.That (vm.SetupSteps [1].Label, Is.EqualTo ("2. Inicio de la 1ª parte"));

			vm.Project.Scoreboard = new ScoreboardInfo { NoClock = true };
			vm.UpdateSetup ();
			Assert.That (vm.SetupSteps [0].Label, Is.EqualTo ("✓ Marcador"));

			vm.SetupSteps [1].Go.Execute (null); // marca el inicio de la parte
			Assert.That (vm.SetupSteps [1].Done, Is.True);

			vm.SetupSteps [2].Go.Execute (null); // despliega los jugadores
			Assert.That (vm.Players.ShowChips, Is.True);
			foreach (var c in vm.Players.Chips.Take (5).ToList ())
				vm.Players.ToggleCommand.Execute (c);
			Assert.That (vm.SetupVisible, Is.False, "con los tres pasos hechos la guía desaparece");
		}

		[AvaloniaTest]
		public void SetupGuideCanBeHidden ()
		{
			Open ();
			vm.DismissSetupCommand.Execute (null);
			Assert.That (vm.SetupVisible, Is.False);
			Dispatcher.UIThread.RunJobs ();
			Assert.That (w.FindControl<Border> ("SetupBar").IsVisible, Is.False);
		}

		[AvaloniaTest]
		public void TagButtonsAreGroupedByPhaseInTemplateOrder ()
		{
			Open ();
			var titles = vm.Tagging.Groups.Select (g => g.Title).ToList ();
			Assert.That (titles, Is.EqualTo (new [] { "Ataque", "Defensa", "ABP ofensivas", "ABP defensivas", "Acciones", "Disciplina", "Otras" }));
			Assert.That (vm.Tagging.Groups.SelectMany (g => g.Buttons).Count (), Is.EqualTo (vm.Tagging.Buttons.Count), "ningún botón se pierde");
			Assert.That (vm.Tagging.Groups.First (g => g.Title == "Otras").Buttons.Select (b => b.Name), Is.EqualTo (new [] { "Corte extra" }));
		}

		[Test]
		public void DashboardWithoutKnownCategoriesHasOneUntitledGroup ()
		{
			var p = new Project { Dashboard = new Dashboard { Name = "Baloncesto" }, Timeline = new System.Collections.Generic.List<TimelineEvent> () };
			p.Dashboard.List.Add (new AnalysisEventButton { EventType = new AnalysisEventType { Name = "Triple" } });
			var t = new TaggingViewModel (p, () => new Time (0), _ => { });
			Assert.That (t.Groups.Count, Is.EqualTo (1));
			Assert.That (t.Groups [0].HasTitle, Is.False);
		}

		[AvaloniaTest]
		public void QuintetCollapsesOnceTheFiveArePicked ()
		{
			Open ();
			Assert.That (vm.Players.ShowChips, Is.True, "quinteto inicial: jugadores a la vista");
			foreach (var c in vm.Players.Chips.Take (5).ToList ())
				vm.Players.ToggleCommand.Execute (c);
			Assert.That (vm.Players.ShowChips, Is.False, "con cinco en pista se pliega");
			vm.Players.ToggleExpandedCommand.Execute (null);
			Assert.That (vm.Players.ShowChips, Is.True);
			Assert.That (vm.Players.ExpandText, Is.EqualTo ("Ocultar jugadores"));
			vm.Players.ToggleExpandedCommand.Execute (null);
			vm.Players.StartChangeCommand.Execute (null);
			Assert.That (vm.Players.ShowChips, Is.True, "al marcar un cambio se despliega");
		}

		[AvaloniaTest]
		public void PeriodButtonsLiveInTheScoreBar ()
		{
			Open ();
			var bar = w.FindControl<Border> ("ScoreBar");
			Assert.That (bar.GetVisualDescendants ().OfType<ItemsControl> ().Any (x => x.Name == "PeriodButtons"));
			Assert.That (vm.Clock.PeriodText, Is.EqualTo ("Antes del saque"));
		}

		[AvaloniaTest]
		public void TaggingShowsAToastAndUndoClearsIt ()
		{
			Open ();
			var b = vm.Tagging.Buttons.First (x => x.Name == "Tiro a puerta");
			player.Position = 125000;
			b.Tag.Execute (b);
			Assert.That (vm.Toast, Does.StartWith ("✓ Tiro a puerta · "));
			Dispatcher.UIThread.RunJobs ();
			Assert.That (w.FindControl<Border> ("TagToast").IsVisible, Is.True);
			vm.UndoCommand.Execute (null);
			Assert.That (vm.Toast, Is.Null);
			Assert.That (vm.Project.Timeline.Count (e => e.EventType?.Name == "Tiro a puerta"), Is.EqualTo (0));
		}

		[AvaloniaTest]
		public void ShortcutsWindowListsEventKeysAndClosesWithEscape ()
		{
			Open ();
			Assert.That (vm.EventShortcuts.Any (s => s.Action == "Tiro a puerta" && s.Key == "D"));
			Assert.That (vm.EventShortcuts.Any (s => s.Action == "Gol en contra" && s.Key == "Mayús+G"));
			vm.ToggleShortcutsCommand.Execute (null);
			Dispatcher.UIThread.RunJobs ();
			Assert.That (w.FindControl<Border> ("ShortcutsOverlay").IsVisible, Is.True);
			int events = vm.Project.Timeline.Count;
			w.KeyPressQwerty (PhysicalKey.D, RawInputModifiers.None);
			Assert.That (vm.Project.Timeline.Count, Is.EqualTo (events), "con los atajos abiertos una tecla no etiqueta");
			w.KeyPress (Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
			Assert.That (vm.ShortcutsOpen, Is.False);
		}

		// Probado en Windows (20/12/2026): las tarjetas no dejaban elegir jugador y la expulsión no podía sacar a nadie
		[AvaloniaTest]
		public void CardsAskForThePlayerWithoutThePitchAndTheRedCardExpels ()
		{
			Open ();
			vm.Project.Scoreboard = new ScoreboardInfo { NoClock = true };
			vm.Periods.Items [0].Mark.Execute (null);
			foreach (var c in vm.Players.Chips.Take (5).ToList ())
				vm.Players.ToggleCommand.Execute (c);
			player.Position = 60000;
			var red = vm.Tagging.Buttons.First (x => x.Name == "Roja");
			red.Tag.Execute (red);
			Assert.That (vm.Zone.Asking, Is.True, "la tarjeta pide el jugador aunque no vaya al campo");
			Assert.That (vm.Zone.PlayersOnly, Is.True);
			Assert.That (vm.Zone.AskTitle, Does.StartWith ("¿A qué jugador?"));
			Assert.That (vm.Players.EventChips.Count, Is.EqualTo (vm.Project.LocalTeamTemplate.List.Count), "toda la plantilla, también el banquillo");
			Dispatcher.UIThread.RunJobs ();
			Assert.That (w.FindControl<Button> ("PlayersAskDone").IsVisible, Is.True);
			Assert.That (w.FindControl<Button> ("ZoneAskClose").IsVisible, Is.False);

			vm.Players.ToggleEventCommand.Execute (vm.Players.EventChips.First (c => c.Player.Number == 3));
			Assert.That (Lineups.OnCourt (vm.Project, false, 60000).Any (x => x.Number == 3), Is.False, "el expulsado sale de pista");
			Assert.That (vm.Players.Expected, Is.EqualTo (4));
			vm.Zone.CloseAskCommand.Execute (null);

			// Un tiro sigue pidiendo el campo
			var shot = vm.Tagging.Buttons.First (x => x.Name == "Tiro a puerta");
			shot.Tag.Execute (shot);
			Assert.That (vm.Zone.PlayersOnly, Is.False);
		}

		// Un lector de pantalla no debe anunciar ningún botón como «Avalonia.Controls…»
		[AvaloniaTest]
		public void EveryVisibleButtonHasAReadableName ()
		{
			Open ();
			foreach (var c in vm.Players.Chips.Take (5).ToList ())
				vm.Players.ToggleCommand.Execute (c);
			Dispatcher.UIThread.RunJobs ();
			// Las flechas internas de barras de desplazamiento y de campos numéricos son del propio Avalonia y de deslizadores (se anuncia el control entero)
			var bad = w.GetVisualDescendants ().OfType<Button> ().Where (b => b.IsEffectivelyVisible && b.FindAncestorOfType<Avalonia.Controls.Primitives.ScrollBar> () == null && b.FindAncestorOfType<ButtonSpinner> () == null && b.FindAncestorOfType<Slider> () == null)
				.Select (b => (b, Name: ControlAutomationPeer.CreatePeerForElement (b).GetName ()))
				.Where (x => string.IsNullOrWhiteSpace (x.Name) || x.Name.StartsWith ("Avalonia."))
				.Select (x => x.b.GetType ().Name + " " + (ToolTip.GetTip (x.b) ?? x.b.Name ?? "?") + " → «" + x.Name + "»").ToList ();
			Assert.That (bad, Is.Empty, string.Join ("\n", bad));
		}
	}
}
