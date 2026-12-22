//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Interfaces;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Core.Store.Playlists;
using Futsal5Lab.Multimedia.GStreamer;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Un clip a exportar: tramo del vídeo original en milisegundos y velocidad de reproducción.</summary>
	public record ClipSegment (long StartMs, long DurationMs, double Rate, string Title);

	/// <summary>Categoría de evento con su número de eventos, para elegir qué clips exportar.</summary>
	public partial class ClipCategory : ObservableObject
	{
		public string Name { get; init; }
		public int Count { get; init; }
		[ObservableProperty] bool isChecked = true;
		public string Label => Name + " (" + Count + ")";
	}

	/// <summary>
	/// Exporta a un único vídeo los clips de los eventos de las categorías elegidas, en orden de tiempo, o una lista
	/// guardada. Cada clip es el tramo [inicio, fin] del evento en el vídeo del partido; a cámara lenta, la mitad de velocidad.
	/// Una lista guarda copias de esos clips dentro del proyecto, así que no cambia si luego se editan los eventos.
	/// </summary>
	public partial class ClipExportViewModel : ObservableObject
	{
		readonly Project project;
		readonly Action save;
		GstVideoEditor editor;

		public ClipExportViewModel (Project project, Action save)
		{
			this.project = project;
			this.save = save;
			Refresh ();
		}

		public List<ClipCategory> Categories { get; private set; } = new List<ClipCategory> ();

		/// <summary>Listas guardadas en el proyecto.</summary>
		// Copia nueva cada vez: con la misma lista la interfaz no se enteraba de las listas añadidas
		public List<Playlist> SavedPlaylists => project.Playlists.ToList ();

		[ObservableProperty] bool slowMotion;
		[ObservableProperty] bool running;
		[ObservableProperty] double progress;
		[ObservableProperty] string status = "";
		[ObservableProperty] string playlistName = "";

		/// <summary>Vuelve a leer las categorías y las listas (tras etiquetar, borrar eventos o guardar listas).</summary>
		public void Refresh ()
		{
			var previous = Categories.ToDictionary (c => c.Name, c => c.IsChecked);
			Categories = project.Timeline.Where (e => !(e is StatEvent) && e.EventType != null)
				.GroupBy (e => e.EventType.Name).OrderBy (g => g.Key)
				.Select (g => new ClipCategory { Name = g.Key, Count = g.Count (), IsChecked = !previous.TryGetValue (g.Key, out bool was) || was })
				.ToList ();
			foreach (var c in Categories)
				c.PropertyChanged += (s, e) => { if (e.PropertyName == nameof (ClipCategory.IsChecked)) OnPropertyChanged (nameof (ClipsText)); };
			OnPropertyChanged (nameof (Categories));
			OnPropertyChanged (nameof (SavedPlaylists));
			OnPropertyChanged (nameof (ClipsText));
		}

		partial void OnSlowMotionChanged (bool value) => OnPropertyChanged (nameof (ClipsText));

		/// <summary>Número de clips que saldrían con la selección actual.</summary>
		public int ClipCount => CheckedSegments ().Count;

		public string ClipsText => ClipCount + " clips" + (SlowMotion ? " a cámara lenta" : "");

		List<ClipSegment> CheckedSegments () =>
			Segments (project, Categories.Where (c => c.IsChecked).Select (c => c.Name), SlowMotion);

		/// <summary>Clips de las categorías elegidas, en orden de tiempo. Eventos sin duración o de estadística quedan fuera.</summary>
		public static List<ClipSegment> Segments (Project p, IEnumerable<string> categories, bool slow)
		{
			var wanted = new HashSet<string> (categories);
			return p.Timeline
				.Where (e => !(e is StatEvent) && e.EventType != null && wanted.Contains (e.EventType.Name) && e.Stop != null && e.Start != null)
				.Where (e => e.Stop.MSeconds > e.Start.MSeconds)
				.OrderBy (e => e.Start.MSeconds)
				.Select (e => new ClipSegment (e.Start.MSeconds, e.Stop.MSeconds - e.Start.MSeconds, slow ? 0.5 : 1,
					e.EventType.Name + " · min " + MatchTime.Minute (p, e)))
				.ToList ();
		}

		/// <summary>Clips de una lista guardada, con su velocidad.</summary>
		public static List<ClipSegment> SegmentsOf (Playlist list) =>
			list.Elements.OfType<PlaylistPlayElement> ().Where (x => x.Play != null)
				.Select (x => new ClipSegment (x.Play.Start.MSeconds, x.Play.Stop.MSeconds - x.Play.Start.MSeconds, x.Play.Rate, x.Play.Name ?? ""))
				.ToList ();

		/// <summary>Guarda la selección actual como lista dentro del proyecto.</summary>
		[RelayCommand]
		void SaveAsPlaylist ()
		{
			var segments = CheckedSegments ();
			if (segments.Count == 0) {
				Status = "No hay clips que guardar con las categorías elegidas.";
				return;
			}
			string name = string.IsNullOrWhiteSpace (PlaylistName) ? "Lista " + (project.Playlists.Count + 1) : PlaylistName.Trim ();
			project.Playlists.Add (new Playlist { Name = name, Elements = segments.Select (ToElement).Cast<IPlaylistElement> ().ToList () });
			PlaylistName = "";
			save ();
			Refresh ();
			Status = "Lista «" + name + "» guardada con " + segments.Count + " clips.";
		}

		static PlaylistPlayElement ToElement (ClipSegment s)
		{
			var play = new TimelineEvent {
				EventType = new AnalysisEventType { Name = s.Title },
				Start = new Time ((int)s.StartMs), Stop = new Time ((int)(s.StartMs + s.DurationMs)),
				EventTime = new Time ((int)s.StartMs), Rate = (float)s.Rate
			};
			return new PlaylistPlayElement (play);
		}

		/// <summary>Borra una lista guardada.</summary>
		public void DeletePlaylist (Playlist list)
		{
			project.Playlists.Remove (list);
			save ();
			Refresh ();
			Status = "Lista «" + list.Name + "» borrada.";
		}

		/// <summary>Exporta los clips de las categorías elegidas al fichero indicado.</summary>
		public void Export (string outputPath) => Run (CheckedSegments (), outputPath);

		/// <summary>Exporta una lista guardada al fichero indicado.</summary>
		public void ExportPlaylist (Playlist list, string outputPath) => Run (SegmentsOf (list), outputPath);

		void Run (List<ClipSegment> segments, string outputPath)
		{
			if (Running || string.IsNullOrEmpty (outputPath))
				return;
			string file = project.Description.FileSet.FirstOrDefault ()?.FilePath;
			if (file == null || segments.Count == 0) {
				Status = "No hay clips que exportar.";
				return;
			}
			editor = new GstVideoEditor { EncodingSettings = EncodingSettings.DefaultRenderingSettings (outputPath) };
			string error = null;
			editor.Error += (s, m) => error = m;
			editor.Progress += pr => Dispatcher.UIThread.Post (() => Progress = pr * 100);
			foreach (var s in segments)
				editor.AddSegment (file, s.StartMs, s.DurationMs, s.Rate, s.Title, true, new Futsal5Lab.Core.Common.Area ());
			Running = true;
			Progress = 0;
			Status = "Exportando " + segments.Count + " clips…";
			editor.Start ();
			var ed = editor;
			_ = Task.Run (() => {
				ed.Wait (TimeSpan.FromHours (4));
				ed.Dispose ();
				Dispatcher.UIThread.Post (() => {
					Running = false;
					Status = error != null ? "Error al exportar: " + error : "Exportados " + segments.Count + " clips a " + outputPath;
				});
			});
		}

		[RelayCommand]
		public void Cancel ()
		{
			editor?.Cancel ();
			Status = "Exportación cancelada.";
		}
	}
}
