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

	/// <summary>Trozo del vídeo exportado: un clip o, si Sketch no es null, el fotograma con ese dibujo parado.</summary>
	public record ClipPiece (ClipSegment Clip, FrameSketch Sketch);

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

		/// <summary>Fotograma a resolución completa, para los dibujos. Null: se exporta sin dibujos.</summary>
		readonly Func<int, SkiaSharp.SKBitmap> frameAt;

		public const string ALL_PLAYERS = "Todos los jugadores";

		public ClipExportViewModel (Project project, Action save, Func<int, SkiaSharp.SKBitmap> frameAt = null)
		{
			this.project = project;
			this.frameAt = frameAt;
			this.save = save;
			Refresh ();
		}

		public List<ClipCategory> Categories { get; private set; } = new List<ClipCategory> ();

		/// <summary>Listas guardadas en el proyecto.</summary>
		// Copia nueva cada vez: con la misma lista la interfaz no se enteraba de las listas añadidas
		public List<Playlist> SavedPlaylists => project.Playlists.ToList ();

		[ObservableProperty] bool slowMotion;
		/// <summary>Parar el vídeo unos segundos en cada dibujo guardado dentro del clip.</summary>
		[ObservableProperty] bool includeSketches = true;
		public bool HasSketches => frameAt != null && project.FrameSketches?.Any (s => s.Shapes?.Count > 0) == true;
		[ObservableProperty] List<string> playerChoices = new List<string> { ALL_PLAYERS };
		[ObservableProperty] string player = ALL_PLAYERS;
		partial void OnPlayerChanged (string value) => OnPropertyChanged (nameof (ClipsText));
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
			string who = Player;
			PlayerChoices = new [] { ALL_PLAYERS }.Concat (project.Timeline.Where (e => !(e is StatEvent) && e.Players != null).SelectMany (e => e.Players)
				.OrderBy (p => p.Number).Select (PlayerName).Distinct ()).ToList ();
			Player = who != null && PlayerChoices.Contains (who) ? who : ALL_PLAYERS;
			OnPropertyChanged (nameof (HasSketches));
			OnPropertyChanged (nameof (Categories));
			OnPropertyChanged (nameof (SavedPlaylists));
			OnPropertyChanged (nameof (ClipsText));
		}

		partial void OnSlowMotionChanged (bool value) => OnPropertyChanged (nameof (ClipsText));

		/// <summary>Número de clips que saldrían con la selección actual.</summary>
		public int ClipCount => CheckedSegments ().Count;

		public string ClipsText => ClipCount + " clips" + (SlowMotion ? " a cámara lenta" : "");

		List<ClipSegment> CheckedSegments () =>
			Segments (project, Categories.Where (c => c.IsChecked).Select (c => c.Name), SlowMotion, Player);

		static string PlayerName (Player p) => (p.Number + " · " + p.Name + " " + p.LastName).Trim ();

		/// <summary>Clips de las categorías elegidas, en orden de tiempo. Eventos sin duración o de estadística quedan fuera.</summary>
		public static List<ClipSegment> Segments (Project p, IEnumerable<string> categories, bool slow, string player = null)
		{
			var wanted = new HashSet<string> (categories);
			return p.Timeline
				.Where (e => !(e is StatEvent) && e.EventType != null && wanted.Contains (e.EventType.Name) && e.Stop != null && e.Start != null)
				.Where (e => player == null || player == ALL_PLAYERS || e.Players?.Any (x => PlayerName (x) == player) == true)
				.OrderBy (e => e.Start.MSeconds)
				.Select (e => SegmentOf (p, e, slow)).Where (s => s != null)
				.ToList ();
		}

		/// <summary>Clip de un evento, o null si no tiene duración.</summary>
		public static ClipSegment SegmentOf (Project p, TimelineEvent e, bool slow = false)
		{
			if (e?.EventType == null || e.Start == null || e.Stop == null || e.Stop.MSeconds <= e.Start.MSeconds)
				return null;
			string minute = MatchTime.Minute (p, e);
			return new ClipSegment (e.Start.MSeconds, e.Stop.MSeconds - e.Start.MSeconds, slow ? 0.5 : 1,
				e.EventType.Name + (minute.Length > 0 ? " · min " + minute : ""));
		}

		/// <summary>Parte cada clip en los instantes con dibujo: vídeo, fotograma parado con el dibujo, y sigue el vídeo.</summary>
		public static List<ClipPiece> WithSketches (IEnumerable<ClipSegment> clips, IEnumerable<FrameSketch> sketches)
		{
			var all = (sketches ?? Enumerable.Empty<FrameSketch> ()).Where (s => s.Shapes?.Count > 0).OrderBy (s => s.TimeMs).ToList ();
			var pieces = new List<ClipPiece> ();
			foreach (var c in clips) {
				long from = c.StartMs, end = c.StartMs + c.DurationMs;
				foreach (var s in all.Where (s => s.TimeMs >= c.StartMs && s.TimeMs < end)) {
					if (s.TimeMs > from)
						pieces.Add (new ClipPiece (c with { StartMs = from, DurationMs = s.TimeMs - from }, null));
					pieces.Add (new ClipPiece (c with { StartMs = s.TimeMs, DurationMs = SketchPlaybackViewModel.SHOW_MS, Rate = 1 }, s));
					from = s.TimeMs;
				}
				pieces.Add (new ClipPiece (c with { StartMs = from, DurationMs = end - from }, null));
			}
			return pieces;
		}

		/// <summary>Clips de una lista guardada, con su velocidad.</summary>
		public static List<ClipSegment> SegmentsOf (Playlist list) =>
			list.Elements.OfType<PlaylistPlayElement> ().Where (x => x.Play != null)
				.Select (x => new ClipSegment (x.Play.Start.MSeconds, x.Play.Stop.MSeconds - x.Play.Start.MSeconds, x.Play.Rate, TitleOf (x)))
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

		/// <summary>Título de una jugada. Las listas guardadas con la 1.0 solo lo llevan en el tipo de evento.</summary>
		public static string TitleOf (PlaylistPlayElement e) =>
			!string.IsNullOrEmpty (e.Play.Name) ? e.Play.Name : e.Play.EventType?.Name ?? "";

		public static PlaylistPlayElement ToElement (ClipSegment s)
		{
			var play = new TimelineEvent {
				Name = s.Title, EventType = new AnalysisEventType { Name = s.Title },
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
			var pieces = WithSketches (segments, IncludeSketches && frameAt != null ? project.FrameSketches : null);
			Running = true;
			Progress = 0;
			cancelled = false;
			Status = "Exportando " + segments.Count + " clips…";
			var ed = editor;
			Exporting = Task.Run (() => {
				string stills = System.IO.Path.Combine (System.IO.Path.GetTempPath (), "f5-dibujos-" + Guid.NewGuid ().ToString ("N"));
				try {
					AddPieces (ed, file, pieces, stills);
					if (!cancelled) {
						ed.Start ();
						ed.Wait (TimeSpan.FromHours (4));
					}
				} catch (Exception ex) {
					Futsal5Lab.Core.Common.Log.Exception (ex);
					error = ex.Message;
				} finally {
					ed.Dispose ();
					if (System.IO.Directory.Exists (stills))
						System.IO.Directory.Delete (stills, true);
				}
				Dispatcher.UIThread.Post (() => {
					Running = false;
					Status = cancelled ? "Exportación cancelada." : error != null ? "Error al exportar: " + error : "Exportados " + segments.Count + " clips a " + outputPath;
				});
			});
		}

		volatile bool cancelled;

		/// <summary>Exportación en marcha (para las pruebas).</summary>
		public Task Exporting { get; private set; } = Task.CompletedTask;

		void AddPieces (GstVideoEditor ed, string file, List<ClipPiece> pieces, string stills)
		{
			var area = new Futsal5Lab.Core.Common.Area ();
			for (int i = 0; i < pieces.Count && !cancelled; i++) {
				var (c, sketch) = pieces [i];
				if (sketch == null) {
					ed.AddSegment (file, c.StartMs, c.DurationMs, c.Rate, c.Title, true, area);
					continue;
				}
				using var frame = frameAt (sketch.TimeMs);
				if (frame == null)
					continue; // sin ese fotograma el clip sale entero, sin parada
				using var drawn = Futsal5Lab.App.Drawing.FrameDrawingRenderer.Render (frame, sketch.Shapes);
				System.IO.Directory.CreateDirectory (stills);
				string png = System.IO.Path.Combine (stills, i + ".png");
				System.IO.File.WriteAllBytes (png, Futsal5Lab.App.Drawing.FrameDrawingRenderer.ToPng (drawn));
				ed.AddImageSegment (png, 0, c.DurationMs, c.Title, area);
			}
		}

		[RelayCommand]
		public void Cancel ()
		{
			cancelled = true;
			editor?.Cancel ();
			Status = "Exportación cancelada.";
		}
	}
}
