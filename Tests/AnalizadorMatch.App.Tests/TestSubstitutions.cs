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
using System.Linq;
using Avalonia.Controls;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>Quinteto inicial, «Marcar cambio» (sale/entra) y portero-jugador.</summary>
	public class TestSubstitutions
	{
		Project project;
		Team team;
		int now;
		readonly Stack<(string Label, Action Undo, Action Redo)> undo = new ();

		[SetUp]
		public void SetUp ()
		{
			team = Team.DefaultTemplate (10); // el 1 es portero por defecto
			project = new Project {
				Description = new ProjectDescription (), Periods = new List<Period> (), Timers = new List<Timer> (),
				Timeline = new List<TimelineEvent> (), LocalTeamTemplate = team, VisitorTeamTemplate = new Team (),
				Scoreboard = new ScoreboardInfo { NoClock = true }
			};
			project.Periods.Add (new Period { Name = "1", Nodes = new List<TimeNode> { new TimeNode { Start = new Time (0), Stop = new Time (1200000) } } });
			now = 0;
			undo.Clear ();
		}

		PlayersViewModel Panel () => new PlayersViewModel (project, () => null, () => { }, () => now, (l, u, r) => undo.Push ((l, u, r)));

		PlayerChip Chip (PlayersViewModel vm, int number) => vm.Chips.First (c => c.Player.Number == number);

		void StartingFive (PlayersViewModel vm, params int[] numbers)
		{
			foreach (int n in numbers)
				vm.ToggleCommand.Execute (Chip (vm, n));
		}

		[Test]
		public void GoalkeeperComesFromThePositionAndTheDefaultTeam ()
		{
			Assert.That (Lineups.IsGoalkeeper (team.List [0]), Is.True, "el 1 de la plantilla por defecto");
			Assert.That (Lineups.IsGoalkeeper (team.List [1]), Is.False);
			foreach (var pos in new [] { "Portero", "portero suplente", "POR", "PT", "Guardameta" })
				Assert.That (Lineups.IsGoalkeeper (new Player { Position = pos }), Is.True, pos);
			Assert.That (Lineups.IsGoalkeeper (new Player { Position = "Pívot" }), Is.False);
			Assert.That (new PlayerChip { Player = team.List [0] }.Label, Is.EqualTo ("1 P"));
		}

		[Test]
		public void StartingFiveThenChangesGoThroughMarkChange ()
		{
			var vm = Panel ();
			Assert.That (vm.TargetText, Does.StartWith ("Quinteto inicial"));
			StartingFive (vm, 1, 2, 3, 4, 5);
			Assert.That (vm.CourtFull, Is.True);
			Assert.That (vm.CanStartChange, Is.True);
			Assert.That (vm.CourtChips.Select (c => c.Player.Number), Is.EqualTo (new [] { 1, 2, 3, 4, 5 }));

			// Con cinco en pista un clic no cambia el quinteto: abre «Marcar cambio» con el jugador elegido
			now = 300000;
			vm.ToggleCommand.Execute (vm.CourtChips.First (c => c.Player.Number == 4));
			Assert.That (vm.Changing, Is.True);
			Assert.That (vm.ConfirmChangeCommand.CanExecute (null), Is.False, "falta quién entra");
			vm.ToggleCommand.Execute (vm.BenchChips.First (c => c.Player.Number == 7));
			Assert.That (vm.ConfirmChangeCommand.CanExecute (null), Is.True);
			Assert.That (vm.ChangeText, Does.Contain ("Sale: 4").And.Contain ("Entra: 7"));
			vm.ConfirmChangeCommand.Execute (null);

			Assert.That (vm.Changing, Is.False);
			Assert.That (Lineups.OnCourt (project, false, 300000).Select (p => p.Number), Is.EquivalentTo (new [] { 1, 2, 3, 5, 7 }));
			var change = Lineups.Changes (project, false).Last ();
			Assert.That (change.Out.Number, Is.EqualTo (4), "un solo SubstitutionEvent con In y Out, como el Programa A");
			Assert.That (change.In.Number, Is.EqualTo (7));

			// Ctrl+Z deshace el cambio entero
			Assert.That (undo.Peek ().Label, Is.EqualTo ("Cambio: 4 por 7"));
			undo.Pop ().Undo ();
			Assert.That (Lineups.OnCourt (project, false, 300000).Select (p => p.Number), Is.EquivalentTo (new [] { 1, 2, 3, 4, 5 }));
		}

		// El botón «Marcar cambio» siempre se ve; se activa con el quinteto completo
		[Avalonia.Headless.NUnit.AvaloniaTest]
		public void MarkChangeButtonIsAlwaysVisibleAndEnabledWithFiveOnCourt ()
		{
			var dir = System.IO.Path.Combine (System.IO.Path.GetTempPath (), "am-chg-" + Guid.NewGuid ().ToString ("N"));
			try {
				var projects = new ProjectsViewModel (new AnalizadorMatch.App.AppServices (dir),
					f => new MediaFile { FilePath = f, Duration = new Time (1200000), Fps = 25, HasVideo = true });
				var vm = new MainWindowViewModel (projects);
				var w = new AnalizadorMatch.App.Views.MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = "/v.mp4";
				projects.CreateCommand.Execute (null);
				Avalonia.Threading.Dispatcher.UIThread.RunJobs ();
				var button = w.FindControl<Avalonia.Controls.Button> ("StartChangeButton");
				Assert.That (button.IsVisible, Is.True);
				Assert.That (button.IsEffectivelyEnabled, Is.False, "sin quinteto inicial");
				foreach (var c in vm.Players.Chips.Take (5).ToList ())
					vm.Players.ToggleCommand.Execute (c);
				Avalonia.Threading.Dispatcher.UIThread.RunJobs ();
				Assert.That (button.IsEffectivelyEnabled, Is.True);
			} finally {
				System.IO.Directory.Delete (dir, true);
			}
		}

		[Test]
		public void CancelLeavesTheLineupUntouched ()
		{
			var vm = Panel ();
			StartingFive (vm, 1, 2, 3, 4, 5);
			int changes = Lineups.Changes (project, false).Count;
			vm.StartChangeCommand.Execute (null);
			vm.ToggleCommand.Execute (vm.CourtChips [1]);
			vm.CancelChangeCommand.Execute (null);
			Assert.That (Lineups.Changes (project, false).Count, Is.EqualTo (changes));
			Assert.That (vm.Chips.Any (c => c.Picked), Is.False);
		}

		[Test]
		public void KeeperOutForAFieldPlayerAsksAndCountsFlyingKeeperTime ()
		{
			var vm = Panel ();
			StartingFive (vm, 1, 2, 3, 4, 5);
			// 15:00: sale el portero (1) y entra el 8 → ¿portero-jugador? Sí
			now = 900000;
			vm.StartChangeCommand.Execute (null);
			vm.ToggleCommand.Execute (vm.CourtChips.First (c => c.Player.Number == 1));
			vm.ToggleCommand.Execute (vm.BenchChips.First (c => c.Player.Number == 8));
			vm.ConfirmChangeCommand.Execute (null);
			Assert.That (vm.AskFlyingKeeper, Is.True, "pregunta antes de registrar");
			Assert.That (Lineups.OnCourt (project, false, now).Any (p => p.Number == 1), Is.True, "aún no se ha aplicado");
			vm.AnswerFlyingKeeperCommand.Execute ("true");
			Assert.That (vm.FlyingKeeperOn, Is.True);
			Assert.That (Lineups.Changes (project, false).Last ().Reason, Is.EqualTo (SubstitutionReason.PositionChange));

			// Gol en contra a las 16:00 con PJ; a las 17:00 vuelve el portero: termina el PJ
			project.Timeline.Add (new TimelineEvent { EventType = new AnalysisEventType { Name = Lineups.GOAL_AGAINST },
				Start = new Time (960000), Stop = new Time (965000), EventTime = new Time (960000) });
			now = 1020000;
			vm.Refresh ();
			vm.StartChangeCommand.Execute (null);
			vm.ToggleCommand.Execute (vm.CourtChips.First (c => c.Player.Number == 8));
			vm.ToggleCommand.Execute (vm.BenchChips.First (c => c.Player.Number == 1));
			vm.ConfirmChangeCommand.Execute (null);
			Assert.That (vm.AskFlyingKeeper, Is.False, "entra un portero: no se pregunta");
			Assert.That (Lineups.FlyingKeeperAt (project, false, 1000000), Is.True);
			Assert.That (Lineups.FlyingKeeperAt (project, false, 1100000), Is.False);

			var pj = Lineups.FlyingKeeper (new [] { (project, 1200000) }, false);
			Assert.That (pj.Minutes, Is.EqualTo ("2:00"));
			Assert.That (pj.Against, Is.EqualTo (1));
		}

		[Test]
		public void AnsweringNoIsANormalChangeWithoutFlyingKeeperTime ()
		{
			var vm = Panel ();
			StartingFive (vm, 1, 2, 3, 4, 5);
			now = 600000;
			vm.StartChangeCommand.Execute (null);
			vm.ToggleCommand.Execute (vm.CourtChips.First (c => c.Player.Number == 1));
			vm.ToggleCommand.Execute (vm.BenchChips.First (c => c.Player.Number == 9));
			vm.ConfirmChangeCommand.Execute (null);
			vm.AnswerFlyingKeeperCommand.Execute ("false");
			Assert.That (vm.FlyingKeeperOn, Is.False);
			Assert.That (Lineups.FlyingKeeper (new [] { (project, 1200000) }, false).Ms, Is.EqualTo (0));
		}

		[Test]
		public void KeepersCanBeMarkedInTheOpenMatch ()
		{
			var vm = Panel ();
			vm.PickKeepersCommand.Execute (null);
			Assert.That (vm.PickingKeepers, Is.True);
			vm.ToggleCommand.Execute (Chip (vm, 10));
			Assert.That (Lineups.IsGoalkeeper (team.List.First (p => p.Number == 10)), Is.True);
			Assert.That (Lineups.OnCourt (project, false, 0), Is.Empty, "marcar portero no mete al jugador en pista");
			vm.ToggleCommand.Execute (Chip (vm, 1));
			Assert.That (Lineups.IsGoalkeeper (team.List [0]), Is.False);
			vm.PickKeepersCommand.Execute (null);
			Assert.That (vm.PickingKeepers, Is.False);
		}

		[Test]
		public void TeamEditorCheckboxWritesThePosition ()
		{
			var row = new PlayerRow { Position = "" };
			row.IsGoalkeeper = true;
			Assert.That (row.Position, Is.EqualTo ("Portero"));
			row.IsGoalkeeper = false;
			Assert.That (row.Position, Is.EqualTo (""));
			row.Position = "Guardameta";
			Assert.That (row.IsGoalkeeper, Is.True);
		}
	}
}
