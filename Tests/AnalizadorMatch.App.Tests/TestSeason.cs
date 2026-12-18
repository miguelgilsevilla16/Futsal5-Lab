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
using System.Linq;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestSeason
	{
		static ProjectDescription Match (string season, int day, string local = "Local", string visitor = "Visitante") =>
			new ProjectDescription { Season = season, MatchDate = new DateTime (2026, 10, day), LocalName = local, VisitorName = visitor };

		[Test]
		public void OfSeasonIgnoresCaseAndSpacesAndOrdersByDate ()
		{
			var all = new List<ProjectDescription> {
				Match (" 2026/27 ", 20), Match ("2025/26", 5), Match ("2026/27", 3), Match ("", 1),
			};
			var found = SeasonTotals.OfSeason (all, "2026/27");
			Assert.That (found.Select (d => d.MatchDate.ToLocalTime ().Day), Is.EqualTo (new [] { 3, 20 }));
			Assert.That (SeasonTotals.OfSeason (all, "  ").Count, Is.EqualTo (0));
		}

		[Test]
		public void CategoriesAndPlayersAddUpAcrossMatches ()
		{
			var m1 = new List<StatRow> { new StatRow { Name = "Gol", Count = 2, TotalMs = 4000 }, new StatRow { Name = "Falta", Count = 1, TotalMs = 1000 } };
			var m2 = new List<StatRow> { new StatRow { Name = "Gol", Count = 1, TotalMs = 2000 } };
			var cats = SeasonTotals.Categories (new [] { m1, m2 });
			Assert.That (cats.First (c => c.Name == "Gol").Count, Is.EqualTo (3));
			Assert.That (cats.First (c => c.Name == "Gol").TotalMs, Is.EqualTo (6000));
			Assert.That (cats.First (c => c.Name == "Falta").Count, Is.EqualTo (1));

			var p1 = new List<PlayerStatRow> { new PlayerStatRow { Label = "Ana", Events = 4, Goals = 1 } };
			var p2 = new List<PlayerStatRow> { new PlayerStatRow { Label = "Ana", Events = 2, Goals = 2 }, new PlayerStatRow { Label = "Luis", Events = 9, Goals = 0 } };
			var pl = SeasonTotals.Players (new [] { p1, p2 });
			Assert.That (pl.First (p => p.Label == "Ana").Events, Is.EqualTo (6));
			Assert.That (pl.First (p => p.Label == "Ana").Goals, Is.EqualTo (3));
			Assert.That (pl.First ().Label, Is.EqualTo ("Luis"), "ordenado por eventos");
		}

		[Test]
		public void CategoriesOfCountsGameEventsOnly ()
		{
			var project = new Project ();
			var gol = new AnalysisEventType { Name = "Gol" };
			project.Timeline.Add (new TimelineEvent { EventType = gol, Start = new Time (1000), Stop = new Time (3000) });
			project.Timeline.Add (new TimelineEvent { EventType = gol, Start = new Time (5000), Stop = new Time (5000) });
			project.Timeline.Add (new StatEvent { EventType = new AnalysisEventType { Name = "Cambio" }, Start = new Time (0), Stop = new Time (0) });
			var cats = SeasonTotals.CategoriesOf (project);
			Assert.That (cats.Count, Is.EqualTo (1), "los cambios de jugadores no cuentan");
			Assert.That (cats [0].Count, Is.EqualTo (2));
			Assert.That (cats [0].TotalMs, Is.EqualTo (2000));
		}

		[Test]
		public void WriteExcelKeepsTheThreeSheetsAndValues ()
		{
			var matches = new List<SeasonMatch> { new SeasonMatch { Title = "Local – Visitante", Date = "03/10/2026", LocalGoals = 3, VisitorGoals = 1, Events = 12 } };
			var cats = new List<StatRow> { new StatRow { Name = "Gol", Count = 4, TotalMs = 8000 } };
			var players = new List<PlayerStatRow> { new PlayerStatRow { Label = "Ana", Events = 7, Goals = 2 } };
			using var ms = new MemoryStream ();
			SeasonTotals.WriteExcel (ms, matches, cats, players);
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			Assert.That (wb.Worksheets.Select (w => w.Name).ToList (), Is.EqualTo (new [] { "Partidos", "Categorías", "Jugadores" }));
			Assert.That (wb.Worksheet ("Partidos").Cell (2, 3).GetString (), Is.EqualTo ("3 – 1"));
			Assert.That (wb.Worksheet ("Categorías").Cell (2, 2).GetValue<int> (), Is.EqualTo (4));
			Assert.That (wb.Worksheet ("Jugadores").Cell (2, 5).GetValue<int> (), Is.EqualTo (2));
		}
	}
}
