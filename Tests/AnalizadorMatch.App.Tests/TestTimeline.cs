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
using AnalizadorMatch.App;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Views;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestTimeline
	{
		[AvaloniaTest]
		public void TimelineShowsVideoLengthTracksAndEvents ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-tl-" + Guid.NewGuid ().ToString ("N"));
			try {
				var fake = new FakePlayer ();
				var projects = new ProjectsViewModel (new AppServices (dir),
					p => new MediaFile { FilePath = p, Duration = new Time (600000), Fps = 25, HasVideo = true });
				var player = new PlayerViewModel (() => fake);
				var vm = new MainWindowViewModel (projects, player);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				projects.VideoPath = "/videos/partido.mp4";
				projects.CreateCommand.Execute (null);

				var tl = vm.Timeline;
				Assert.That (tl.Tracks.Count, Is.EqualTo (3));
				Assert.That (tl.Tracks.All (t => t.Events.Count == 0));

				// Etiquetar en 01:00 y 05:00
				foreach (int ms in new[] { 60000, 300000 }) {
					player.Position = ms;
					vm.Tagging.Buttons [0].Tag.Execute (vm.Tagging.Buttons [0]);
				}
				Assert.That (tl.Tracks [1].Events.Count + tl.Tracks [2].Events.Count, Is.EqualTo (0), "no overlap: first level");
				Assert.That (tl.Tracks [0].Events.Count, Is.EqualTo (2), "events appear on the timeline");
				int version = tl.Version;

				// Clic en la línea temporal: mueve el vídeo
				Dispatcher.UIThread.RunJobs ();
				var view = w.FindControl<TimelineControl> ("TimelineView");
				Assert.That (view.Bounds.Width, Is.GreaterThan (600 * 4 - 1), "ruler spans the whole video (10 min at 4 px/s)");
				view.Position = 120000;
				Assert.That (fake.Pos, Is.EqualTo (120000));
				Assert.That (version, Is.GreaterThan (0));

				// Todas las categorías en el mismo instante: escalonadas en los 3 niveles
				player.Position = 400000;
				foreach (var b in vm.Tagging.Buttons)
					b.Tag.Execute (b);
				Dispatcher.UIThread.RunJobs ();
				Assert.That (tl.Tracks.Count, Is.EqualTo (3), "always 3 levels");
				Assert.That (tl.Tracks.All (t => t.Events.Count > 0), "overlapping events are staggered");
				Assert.That (tl.Tracks.Sum (t => t.Events.Count), Is.EqualTo (vm.Project.Timeline.Count));
				var sv = w.FindControl<ScrollViewer> ("TimelineScroll");
				int row = tl.Tracks.FindIndex (t => t.Events.Contains (vm.Project.Timeline.Last ()));
				Assert.That (row, Is.EqualTo (tl.LastAdded.Track));
				double y = row * TimelineControl.ROW;
				var hs = w.FindControl<ScrollViewer> ("TimelineHScroll");
				Dispatcher.UIThread.RunJobs ();
				Assert.That (w.FindControl<ScrollViewer> ("TimelineRulerScroll").Offset.X, Is.EqualTo (hs.Offset.X), "ruler follows horizontal scroll");
				Assert.That (y >= sv.Offset.Y && y + TimelineControl.ROW <= sv.Offset.Y + sv.Viewport.Height, "new event scrolled into view");

				// Arrastrar: mover, redimensionar y límites
				var evt = tl.Tracks [0].Events [0];
				Assert.That (evt.Start.MSeconds, Is.LessThan (100000));
				double len = evt.Stop.MSeconds - evt.Start.MSeconds;
				view.DragForTest (evt, "move", 15000);
				Assert.That (evt.Start.MSeconds, Is.EqualTo (50000 + 15000), "moved +15 s");
				Assert.That (evt.Stop.MSeconds - evt.Start.MSeconds, Is.EqualTo (len), "length kept");
				view.DragForTest (evt, "start", -5000);
				Assert.That (evt.Start.MSeconds, Is.EqualTo (60000));
				view.DragForTest (evt, "stop", 100000000);
				Assert.That (evt.Stop.MSeconds, Is.EqualTo (600000), "clamped to video end");
				view.DragForTest (evt, "start", 100000000);
				Assert.That (evt.Stop.MSeconds - evt.Start.MSeconds, Is.EqualTo (200), "minimum length");
				view.DragForTest (evt, "move", -100000000);
				Assert.That (evt.Start.MSeconds, Is.EqualTo (0), "clamped to 0");
				// Guardado: al reabrir el proyecto se conserva
				var reopened = new AppServices (dir).DB.GetProject (vm.Project.ID);
				Assert.That (reopened.Timeline.Any (e => e.Start.MSeconds == 0 && e.Stop.MSeconds == 200));

				// Seleccionar, reproducir solo el evento y borrarlo
				var sel = tl.Tracks [0].Events [0];
				tl.Selected = sel;
				fake.Log = "";
				vm.PlaySelectedCommand.Execute (null);
				Assert.That (fake.Pos, Is.EqualTo (sel.Start.MSeconds));
				Assert.That (fake.Log, Does.Contain ("play;"));
				fake.Pos = sel.Stop.MSeconds + 10;
				player.Tick ();
				Assert.That (fake.Log, Does.EndWith ("pause;"), "stops at the end of the event");
				int before = vm.Project.Timeline.Count;
				var btn = vm.Tagging.Buttons.First (b => b.Button.EventType == sel.EventType);
				int cnt = btn.Count;
				vm.DeleteSelectedCommand.Execute (null);
				Assert.That (vm.Project.Timeline.Count, Is.EqualTo (before - 1));
				Assert.That (tl.Tracks.SelectMany (t => t.Events), Does.Not.Contain (sel));
				Assert.That (btn.Count, Is.EqualTo (cnt - 1), "button counter updated");
				Assert.That (new AppServices (dir).DB.GetProject (vm.Project.ID).Timeline.Count, Is.EqualTo (before - 1), "deletion saved");

				// Deshacer/rehacer: borrar, editar y crear
				vm.UndoCommand.Execute (null);
				Assert.That (vm.Project.Timeline, Does.Contain (sel), "undo delete");
				Assert.That (btn.Count, Is.EqualTo (cnt));
				vm.RedoCommand.Execute (null);
				Assert.That (vm.Project.Timeline, Does.Not.Contain (sel), "redo delete");
				vm.UndoCommand.Execute (null);
				int s0 = sel.Start.MSeconds;
				vm.EventEdited (sel, s0, sel.Stop.MSeconds);
				sel.Start = new Time (s0 + 1000);
				vm.Timeline.Refresh ();
				vm.UndoCommand.Execute (null); // la edición registrada no cambió nada; vuelve a s0
				Assert.That (sel.Start.MSeconds, Is.EqualTo (s0));
				int n = vm.Project.Timeline.Count;
				var cb = vm.Tagging.Buttons [0];
				cb.Tag.Execute (cb);
				vm.UndoCommand.Execute (null);
				Assert.That (vm.Project.Timeline.Count, Is.EqualTo (n), "undo tag");
				vm.RedoCommand.Execute (null);
				Assert.That (vm.Project.Timeline.Count, Is.EqualTo (n + 1), "redo tag");
				Assert.That (new AppServices (dir).DB.GetProject (vm.Project.ID).Timeline.Count, Is.EqualTo (n + 1), "saved");

				// Seguir el cabezal al reproducir
				var hsc = w.FindControl<ScrollViewer> ("TimelineHScroll");
				Dispatcher.UIThread.RunJobs ();
				hsc.Offset = new Avalonia.Vector (0, 0);
				fake.Playing = true;
				player.Playing = true;
				fake.Pos = 590000;
				player.Tick ();
				Dispatcher.UIThread.RunJobs ();
				Assert.That (hsc.Offset.X, Is.GreaterThan (0), "timeline follows the playhead");

				string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
				if (!string.IsNullOrEmpty (shots))
					w.CaptureRenderedFrame ().Save (Path.Combine (shots, "linea-temporal.png"));
			} finally {
				Directory.Delete (dir, true);
			}
		}
	}
}
