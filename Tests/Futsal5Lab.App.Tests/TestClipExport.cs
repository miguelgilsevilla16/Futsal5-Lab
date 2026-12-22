//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Collections.Generic;
using System.Linq;
using System;
using System.IO;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Core.Store.Templates;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>Qué clips salen al exportar: categorías elegidas, orden de tiempo, cámara lenta y eventos excluidos.</summary>
	public class TestClipExport
	{
		static Project Make ()
		{
			var p = new Project {
				Description = new ProjectDescription (), Periods = new List<Period> (), Timers = new List<Timer> (),
				Timeline = new List<TimelineEvent> (), LocalTeamTemplate = new Team (), VisitorTeamTemplate = new Team ()
			};
			p.Periods.Add (new Period { Name = "1", Nodes = new List<TimeNode> { new TimeNode { Start = new Time (0) } } });
			void Add (string name, int a, int b, bool stat = false)
			{
				var type = new AnalysisEventType { Name = name };
				TimelineEvent e = stat ? new StatEvent { EventType = type } : new TimelineEvent { EventType = type };
				e.Start = new Time (a);
				e.Stop = new Time (b);
				e.EventTime = new Time (a);
				p.Timeline.Add (e);
			}
			Add ("Tiro a puerta", 60000, 65000);
			Add ("Tiro a puerta", 10000, 15000);
			Add ("Falta cometida", 30000, 33000);
			Add ("Tiro a puerta", 40000, 40000);            // sin duración: fuera
			Add ("Falta cometida", 50000, 52000, stat: true); // estadística: fuera
			return p;
		}

		[Test]
		public void ClipsOfTheChosenCategoryInTimeOrder ()
		{
			var clips = ClipExportViewModel.Segments (Make (), new [] { "Tiro a puerta" }, false);
			Assert.That (clips.Select (c => c.StartMs), Is.EqualTo (new [] { 10000L, 60000L }));
			Assert.That (clips.Select (c => c.DurationMs), Is.EqualTo (new [] { 5000L, 5000L }));
			Assert.That (clips.All (c => c.Rate == 1));
		}

		[Test]
		public void SlowMotionHalvesTheSpeed ()
		{
			var clips = ClipExportViewModel.Segments (Make (), new [] { "Falta cometida" }, true);
			Assert.That (clips, Has.Count.EqualTo (1), "la falta de estadística no entra");
			Assert.That (clips [0].Rate, Is.EqualTo (0.5));
		}

		[Test]
		public void NoCategoryNoClips ()
		{
			Assert.That (ClipExportViewModel.Segments (Make (), new string [0], false), Is.Empty);
		}

		[Test]
		public void CategoriesCountOnlyGameEvents ()
		{
			var vm = new ClipExportViewModel (Make (), () => { });
			var counts = vm.Categories.ToDictionary (c => c.Name, c => c.Count);
			Assert.That (counts ["Tiro a puerta"], Is.EqualTo (3), "incluye el de duración cero, que no sale como clip");
			Assert.That (counts ["Falta cometida"], Is.EqualTo (1), "no cuenta la estadística");
			Assert.That (vm.ClipCount, Is.EqualTo (3), "dos tiros válidos y una falta; sin el de duración cero ni la estadística");
		}

		[Test]
		public void SavedPlaylistKeepsItsClipsAndSurvivesReload ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-list-" + Guid.NewGuid ().ToString ("N"));
			try {
				var p = Make ();
				int saves = 0;
				var vm = new ClipExportViewModel (p, () => saves++);
				vm.Categories.First (c => c.Name == "Tiro a puerta").IsChecked = true;
				vm.Categories.First (c => c.Name == "Falta cometida").IsChecked = false;
				vm.PlaylistName = "Tiros";
				var shown = vm.SavedPlaylists;
				vm.SaveAsPlaylistCommand.Execute (null);
				// La interfaz recibe una lista nueva (con la misma no se refrescaba «Listas guardadas»)
				Assert.That (vm.SavedPlaylists, Is.Not.SameAs (shown));
				Assert.That (vm.SavedPlaylists.Select (l => l.Name), Is.EqualTo (new [] { "Tiros" }));

				Assert.That (saves, Is.EqualTo (1));
				Assert.That (p.Playlists.Select (l => l.Name), Is.EqualTo (new [] { "Tiros" }));
				var saved = ClipExportViewModel.SegmentsOf (p.Playlists [0]);
				Assert.That (saved.Select (c => c.StartMs), Is.EqualTo (new [] { 10000L, 60000L }));
				Assert.That (saved.Select (c => c.DurationMs), Is.EqualTo (new [] { 5000L, 5000L }));

				// Los clips de la lista son copias: cambiar el proyecto después no los modifica
				p.Timeline.Clear ();
				Assert.That (ClipExportViewModel.SegmentsOf (p.Playlists [0]), Has.Count.EqualTo (2));

				// Sobrevive a guardar y releer el proyecto
				var db = new Futsal5Lab.App.AppServices (dir).DB;
				db.UpdateProject (p);
				var re = new Futsal5Lab.App.AppServices (dir).DB.GetProject (p.ID);
				Assert.That (re.Playlists.Select (l => l.Name), Is.EqualTo (new [] { "Tiros" }));
				Assert.That (ClipExportViewModel.SegmentsOf (re.Playlists [0]).Select (c => c.StartMs), Is.EqualTo (new [] { 10000L, 60000L }));

				vm.DeletePlaylist (vm.SavedPlaylists [0]);
				Assert.That (p.Playlists, Is.Empty);
			} finally {
				try { Directory.Delete (dir, true); } catch { }
			}
		}
	}
}
