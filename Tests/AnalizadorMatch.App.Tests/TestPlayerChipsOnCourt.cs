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
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>Al asignar jugadores a un evento solo se ofrecen los que estaban en pista en ese momento.</summary>
	public class TestPlayerChipsOnCourt
	{
		[Test]
		public void EventOffersOnlyPlayersOnCourtAtThatTime ()
		{
			var team = new Team ();
			for (int i = 0; i < 8; i++)
				team.AddDefaultItem (i);
			var p = new Project {
				Description = new ProjectDescription (), Periods = new List<Period> (), Timers = new List<Timer> (),
				Timeline = new List<TimelineEvent> (), LocalTeamTemplate = team, VisitorTeamTemplate = new Team ()
			};
			p.Periods.Add (new Period { Name = "1", Nodes = new List<TimeNode> { new TimeNode { Start = new Time (10000) } } });
			// Quinteto 1-5 en el saque; a los 5:00 sale el 5 y entra el 6
			foreach (var x in team.List.Take (5))
				Lineups.Toggle (p, false, x, 10000);
			Lineups.Toggle (p, false, team.List [5], 310000);
			Lineups.Toggle (p, false, team.List [4], 310000);

			var ev = new TimelineEvent { EventType = new AnalysisEventType { Name = "Tiro a puerta" },
				Start = new Time (100000), Stop = new Time (105000), EventTime = new Time (100000) };
			p.Timeline.Add (ev);
			var vm = new PlayersViewModel (p, () => ev, () => { });

			Assert.That (vm.EventChips.Select (c => c.Player.Number), Is.EquivalentTo (new [] { 1, 2, 3, 4, 5 }));
		}

		[Test]
		public void RivalEventsAssignNoPlayers ()
		{
			var team = new Team ();
			for (int i = 0; i < 3; i++)
				team.AddDefaultItem (i);
			var p = new Project {
				Description = new ProjectDescription (), Periods = new List<Period> (), Timers = new List<Timer> (),
				Timeline = new List<TimelineEvent> (), LocalTeamTemplate = team, VisitorTeamTemplate = new Team ()
			};
			p.Periods.Add (new Period { Name = "1", Nodes = new List<TimeNode> { new TimeNode { Start = new Time (10000) } } });
			Lineups.Toggle (p, false, team.List [0], 10000);
			var rival = new TimelineEvent { EventType = new AnalysisEventType { Name = "Tiro a puerta rival" },
				Start = new Time (100000), Stop = new Time (105000), EventTime = new Time (100000) };
			p.Timeline.Add (rival);
			var vm = new PlayersViewModel (p, () => rival, () => { });

			Assert.That (vm.EventChips, Is.Empty);
			Assert.That (vm.EventPlayersVisible, Is.False);
			Assert.That (vm.EventHeading, Does.StartWith ("Evento del rival"));

			rival.EventType = new AnalysisEventType { Name = "Tiro a puerta" };
			vm.Refresh ();
			Assert.That (vm.EventPlayersVisible, Is.True);
			Assert.That (vm.EventChips.Select (c => c.Player.Number), Is.EquivalentTo (new [] { 1 }));
		}
	}
}
