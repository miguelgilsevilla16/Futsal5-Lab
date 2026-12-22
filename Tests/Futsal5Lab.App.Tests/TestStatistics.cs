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
	public class TestStatistics
	{
		[AvaloniaTest]
		public void StatisticsCountAndTimePerCategory ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-st-" + Guid.NewGuid ().ToString ("N"));
			try {
				var fake = new FakePlayer ();
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = p, Duration = new Time (600000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => fake);
				var vm = new MainWindowViewModel (projects, player);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				vm.ShowSectionCommand.Execute (Section.Statistics);
				Dispatcher.UIThread.RunJobs ();
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);
				Assert.That (vm.Statistics.Summary, Does.Contain ("Aún no hay"));

				var salida = vm.Tagging.Buttons.First (b => b.Name == "Salida de presión");   // 10 s antes, 0 después
				var corner = vm.Tagging.Buttons.First (b => b.Name == "Córner");
				foreach (int ms in new[] { 60000, 120000, 180000 }) {
					player.Position = ms;
					salida.Tag.Execute (salida);
				}
				player.Position = 300000;
				corner.Tag.Execute (corner);

				foreach (var n in new[] { "Tiro", "Tiro a puerta", "Gol a favor", "Pérdida", "Tiro bloqueado", "Parada", "Falta cometida", "Falta cometida", "Falta recibida" }) {
					var b = vm.Tagging.Buttons.First (x => x.Name == n);
					player.Position = 400000;
					b.Tag.Execute (b);
				}
				vm.ShowSectionCommand.Execute (Section.Statistics);
				Dispatcher.UIThread.RunJobs ();
				Assert.That (vm.Statistics.Game, Is.EqualTo ("Tiros: 4 (2 a puerta, 50 %)   ·   Tiros rival: 0 · Paradas: 1   ·   Goles: 1–0   ·   Pérdidas: 1 · Recuperaciones: 0   ·   Faltas: 2 cometidas · 1 recibidas"));
				// Un gol en contra cuenta como tiro del rival en el resumen
				var against = vm.Tagging.Buttons.First (x => x.Name == "Gol en contra");
				against.Tag.Execute (against);
				vm.Statistics.Refresh ();
				Assert.That (vm.Statistics.Game, Does.Contain ("Tiros rival: 1 · Paradas: 1   ·   Goles: 1–1"));
				vm.UndoCommand.Execute (null);
				vm.Statistics.Refresh ();
				var rows = vm.Statistics.Rows;
				Assert.That (rows [0].Name, Is.EqualTo ("Salida de presión"), "sorted by count");
				Assert.That (rows [0].Count, Is.EqualTo (3));
				Assert.That (rows [0].Total, Is.EqualTo ("0:30"));
				Assert.That (rows [0].Average, Is.EqualTo ("0:10"));
				Assert.That (rows [0].Share, Does.StartWith ("23"));
				Assert.That (rows.Single (r => r.Name == "Córner").Count, Is.EqualTo (1));
				Assert.That (rows.Count (r => r.Count == 0), Is.EqualTo (rows.Count - 10));
				Assert.That (vm.Statistics.Summary, Does.StartWith ("13 eventos"));
				string csv = vm.Statistics.ToCsv ();
				Assert.That (csv, Does.Contain ("Salida de presión;3;23,1;30,0;10,0"));
				Assert.That (w.FindControl<StatisticsView> ("StatisticsPage").IsVisible);
				Assert.That (vm.Statistics.Shown.Count, Is.EqualTo (10), "only used categories by default");

				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots))
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "estadisticas.png"));
			} finally {
				Directory.Delete (dir, true);
			}
		}
	}
}
