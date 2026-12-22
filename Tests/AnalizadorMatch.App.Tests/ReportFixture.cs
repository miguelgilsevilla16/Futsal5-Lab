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
using Avalonia.Threading;
using AnalizadorMatch.App;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Views;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;

namespace Tests.App
{
	/// <summary>
	/// Partido completo para los informes (Excel y PDF): quinteto con un cambio, goles, tiros, pérdidas, recuperaciones,
	/// faltas, zonas del campo y dos categorías propias. Necesita Avalonia (crea la ventana principal).
	/// </summary>
	static class ReportFixture
	{
		public static StatisticsViewModel Build (string dir, bool cards = false)
		{
			var fake = new FakePlayer ();
			var projects = new ProjectsViewModel (new AppServices (dir),
				p => new MediaFile { FilePath = p, Duration = new Time (2400000), Fps = 25, HasVideo = true });
			var player = new PlayerViewModel (() => fake);
			var vm = new MainWindowViewModel (projects, player);
			var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			projects.VideoPath = "/videos/partido.mp4";
			projects.Competition = "Liga";
			projects.CreateCommand.Execute (null);
			var p = vm.Project;
			p.Scoreboard = new ScoreboardInfo { NoClock = true };
			var part = vm.Periods.Items [0];
			player.Position = 0; part.Mark.Execute (null);
			player.Position = 2400000; part.Mark.Execute (null);

			var squad = p.LocalTeamTemplate.List.OfType<Player> ().OrderBy (x => x.Number).ToList ();
			foreach (var x in squad.Take (5))
				Lineups.Toggle (p, false, x, 0);
			Lineups.Toggle (p, false, squad [4], 600000);
			Lineups.Toggle (p, false, squad [5], 600000);

			var types = vm.Tagging.Buttons.Where (b => b.Button is AnalysisEventButton).GroupBy (b => b.Name).ToDictionary (g => g.Key, g => (EventType)((AnalysisEventButton)g.First ().Button).EventType);
			int t = 30000;
			void Add (string name, Player who, double x = -1, double y = 0.5)
			{
				EventType type = types.TryGetValue (name, out var et) ? et : new AnalysisEventType { Name = name };
				var e = new TimelineEvent { EventType = type, Start = new Time (t), Stop = new Time (t + 8000), EventTime = new Time (t),
					Players = who == null ? new List<Player> () : new List<Player> { who } };
				if (x >= 0)
					e.FieldPosition = new Coordinates { Points = new List<Point> { new Point (x, y) } };
				p.Timeline.Add (e);
				t += 45000;
			}
			Add ("Tiro a puerta", squad [0], 0.8, 0.4);
			Add ("Gol a favor", squad [0], 0.9, 0.5);
			Add ("Tiro", squad [1], 0.7, 0.7);
			Add ("Pérdida", squad [2], 0.3, 0.2);
			Add ("Recuperación", squad [3], 0.5, 0.5);
			Add ("Recuperación", squad [5], 0.6, 0.3);
			Add ("Falta cometida", squad [1]);
			Add ("Falta recibida", squad [5]);
			Add ("Tiro a puerta rival", null);
			Add ("Gol en contra", null);
			Add ("Asistencia jugada", squad [1]);
			Add ("Robo de balón", squad [3], 0.4, 0.6);
			if (cards) {   // una roja abre 2 minutos con uno menos: cambia la lectura rápida, por eso es opcional
				Add ("Amarilla", squad [1]);
				Add ("Roja", squad [2]);
			}

			vm.ShowSectionCommand.Execute (Section.Statistics);
			Dispatcher.UIThread.RunJobs ();
			vm.Statistics.Refresh ();
			Dispatcher.UIThread.RunJobs ();
			return vm.Statistics;
		}
	}
}
