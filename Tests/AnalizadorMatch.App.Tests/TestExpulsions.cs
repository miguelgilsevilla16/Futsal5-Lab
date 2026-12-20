//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Collections.Generic;
using System.Linq;
using AnalizadorMatch.App.Templates;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>Tarjetas y expulsiones: el expulsado sale, 2 minutos de partido con uno menos o hasta gol del rival.</summary>
	public class TestExpulsions
	{
		Project project;
		Team team;
		int now;

		[SetUp]
		public void SetUp ()
		{
			team = Team.DefaultTemplate (10);
			project = new Project {
				Description = new ProjectDescription (), Periods = new List<Period> (), Timers = new List<Timer> (),
				Timeline = new List<TimelineEvent> (), LocalTeamTemplate = team, VisitorTeamTemplate = new Team (),
				Scoreboard = new ScoreboardInfo { NoClock = true }
			};
			project.Description.FileSet = new MediaFileSet { new MediaFile { Duration = new Time (1200000) } };
			project.Periods.Add (new Period { Name = "1", Nodes = new List<TimeNode> { new TimeNode { Start = new Time (0), Stop = new Time (1200000) } } });
			foreach (var p in team.List.Take (5))
				Lineups.Toggle (project, false, p, 0);
			now = 0;
		}

		Player N (int number) => team.List.First (p => p.Number == number);

		TimelineEvent Add (string name, int t, Player who = null)
		{
			var e = new TimelineEvent { EventType = new AnalysisEventType { Name = name }, Start = new Time (t), Stop = new Time (t + 3000), EventTime = new Time (t),
				Players = who == null ? new List<Player> () : new List<Player> { who } };
			project.Timeline.Add (e);
			return e;
		}

		[Test]
		public void TemplateHasTheCardsAndOldFutsalDashboardsGetThem ()
		{
			var names = FutsalTemplate.Catalog ().Select (b => b.EventType.Name).ToList ();
			Assert.That (names, Does.Contain ("Amarilla").And.Contain ("Doble amarilla").And.Contain ("Roja").And.Contain ("Expulsión rival"));

			var old = FutsalTemplate.Create ();
			old.List.RemoveAll (b => b is AnalysisEventButton ab && FutsalTemplate.Discipline.Contains (ab.EventType.Name));
			Assert.That (FutsalTemplate.AddMissingDiscipline (old), Is.EqualTo (4));
			Assert.That (FutsalTemplate.AddMissingDiscipline (old), Is.EqualTo (0), "no se duplican");
			var other = FutsalTemplate.Create ();
			other.Name = "Mi plantilla";
			other.List.Clear ();
			Assert.That (FutsalTemplate.AddMissingDiscipline (other), Is.EqualTo (0), "solo la plantilla de fútbol sala");
		}

		[Test]
		public void RedCardTakesThePlayerOffForTwoMinutes ()
		{
			Add (Lineups.RED, 300000, N (3));
			Assert.That (Lineups.OnCourt (project, false, 299000).Count, Is.EqualTo (5));
			Assert.That (Lineups.OnCourt (project, false, 300000).Select (p => p.Number), Is.EquivalentTo (new [] { 1, 2, 4, 5 }));
			Assert.That (Lineups.Penalties (project, false).Single (), Is.EqualTo ((300000, 420000)));

			var vm = new PlayersViewModel (project, () => null, () => { }, () => now);
			now = 330000;
			vm.Refresh ();
			Assert.That (vm.Expected, Is.EqualTo (4));
			Assert.That (vm.CourtFull, Is.True, "con 4 se pueden hacer cambios 4 por 4");
			Assert.That (vm.TargetText, Does.Contain ("con uno menos"));
			Assert.That (vm.Chips.Any (c => c.Player.Number == 3), Is.False, "el expulsado no está en el banquillo");

			now = 420000;
			vm.Refresh ();
			Assert.That (vm.CourtFull, Is.False);
			Assert.That (vm.TargetText, Does.StartWith ("Fin de la inferioridad"));
			vm.ToggleCommand.Execute (vm.BenchChips.First (c => c.Player.Number == 6));
			Assert.That (Lineups.OnCourt (project, false, 420000).Count, Is.EqualTo (5));
			Assert.That (vm.CourtFull, Is.True);
		}

		[Test]
		public void SecondYellowAlsoExpelsButAYellowDoesNot ()
		{
			Add (Lineups.YELLOW, 100000, N (2));
			Assert.That (Lineups.OnCourt (project, false, 200000).Count, Is.EqualTo (5));
			Add (Lineups.SECOND_YELLOW, 200000, N (2));
			Assert.That (Lineups.OnCourt (project, false, 200000).Any (p => p.Number == 2), Is.False);
			Assert.That (Lineups.Expelled (project, N (2), 200000), Is.True);
		}

		[Test]
		public void GoalAgainstEndsTheInferiorityAndGoalForDoesNot ()
		{
			Add (Lineups.RED, 300000, N (3));
			Add (Lineups.GOAL_FOR, 330000);
			Add (Lineups.GOAL_AGAINST, 360000);
			Assert.That (Lineups.Penalties (project, false).Single (), Is.EqualTo ((300000, 360000)));
			var x = Lineups.ShortHanded (new [] { (project, 1200000) }, false);
			Assert.That (x.Minutes, Is.EqualTo ("1:00"));
			Assert.That ((x.For, x.Against), Is.EqualTo ((1, 1)));
		}

		[Test]
		public void TheTwoMinutesSkipClockStops ()
		{
			// Reloj parado 30 s (de 5:30 a 6:00): la inferioridad termina 30 s más tarde en el vídeo
			project.Timers.Add (new Timer { Name = MatchTime.STOPS, Nodes = new List<TimeNode> { new TimeNode { Name = MatchTime.STOPS, Start = new Time (330000), Stop = new Time (360000) } } });
			Add (Lineups.RED, 300000, N (3));
			var pen = Lineups.Penalties (project, false).Single ();
			Assert.That (pen.To, Is.EqualTo (450000).Within (100));
			Assert.That (Lineups.ShortHanded (new [] { (project, 1200000) }, false).Minutes, Is.EqualTo ("2:00"));
		}

		[Test]
		public void RivalExpulsionGivesUsOneMore ()
		{
			var e = Add (Lineups.RIVAL_EXPULSION, 600000);
			Assert.That (Lineups.IsRival (e), Is.True, "no se asignan jugadores nuestros");
			Assert.That (Lineups.OnCourt (project, false, 600000).Count, Is.EqualTo (5));
			Add (Lineups.GOAL_FOR, 650000);
			var x = Lineups.ShortHanded (new [] { (project, 1200000) }, true);
			Assert.That (x.Minutes, Is.EqualTo ("0:50"), "nuestro gol acaba la superioridad");
			Assert.That (x.For, Is.EqualTo (1));
		}

		[Test]
		public void DeletingTheCardBringsThePlayerBack ()
		{
			var red = Add (Lineups.RED, 300000, N (3));
			Assert.That (Lineups.OnCourt (project, false, 400000).Count, Is.EqualTo (4));
			project.Timeline.Remove (red);
			Assert.That (Lineups.OnCourt (project, false, 400000).Count, Is.EqualTo (5));
		}
	}
}
