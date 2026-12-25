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
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Core.Store.Playlists;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Una jugada de la lista abierta.</summary>
	public partial class PlaylistRow : ObservableObject
	{
		public PlaylistPlayElement Element { get; init; }
		public string Title { get; init; }
		public string Length { get; init; }
		/// <summary>Se está reproduciendo.</summary>
		[ObservableProperty] bool current;
	}

	/// <summary>
	/// Listas de jugadas del partido: añadir eventos sueltos, ordenarlos, quitarlos y verlos seguidos. Son las mismas
	/// listas de «Exportar clips»; cada jugada es una copia, así que mover el evento después no cambia la lista.
	/// </summary>
	public partial class PlaylistsViewModel : ObservableObject
	{
		readonly Project project;
		readonly PlayerViewModel player;
		readonly Func<TimelineEvent> selectedEvent;
		readonly Action save;
		List<ClipSegment> playing = new List<ClipSegment> ();
		List<PlaylistRow> playingRows = new List<PlaylistRow> ();

		public PlaylistsViewModel (Project project, PlayerViewModel player, Func<TimelineEvent> selectedEvent, Action save)
		{
			this.project = project;
			this.player = player;
			this.selectedEvent = selectedEvent;
			this.save = save;
			if (player != null)
				player.ClipStarted += OnClipStarted;
			Refresh ();
		}

		public void Detach ()
		{
			if (player != null)
				player.ClipStarted -= OnClipStarted;
		}

		[ObservableProperty] List<Playlist> lists = new List<Playlist> ();
		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (HasSelected))]
		Playlist selected;
		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (HasRows), nameof (IsEmptyList))]
		List<PlaylistRow> rows = new List<PlaylistRow> ();
		[ObservableProperty] string newName = "";
		[ObservableProperty] string message;
		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (DeleteLabel))]
		bool confirmingDelete;

		public bool HasSelected => Selected != null;
		public bool HasRows => Rows.Count > 0;
		public bool IsEmptyList => HasSelected && !HasRows;
		public string DeleteLabel => ConfirmingDelete ? "¿Borrar?" : "Borrar";

		partial void OnSelectedChanged (Playlist value)
		{
			ConfirmingDelete = false;
			ReadRows ();
		}

		/// <summary>Vuelve a leer las listas (también se crean y borran desde «Exportar clips»).</summary>
		public void Refresh ()
		{
			var keep = Selected;
			Lists = project.Playlists.ToList ();
			Selected = Lists.Contains (keep) ? keep : Lists.LastOrDefault ();
			ReadRows ();
		}

		void ReadRows () =>
			Rows = Selected == null ? new List<PlaylistRow> () : Selected.Elements.OfType<PlaylistPlayElement> ().Where (e => e.Play != null)
				.Select (e => new PlaylistRow {
					Element = e, Title = ClipExportViewModel.TitleOf (e),
					Length = Math.Max (1, (int)Math.Round ((e.Play.Stop.MSeconds - e.Play.Start.MSeconds) / 1000.0 / (e.Play.Rate > 0 ? e.Play.Rate : 1))) + " s"
				}).ToList ();

		Playlist NewList (string name)
		{
			name = string.IsNullOrWhiteSpace (name) ? null : name.Trim ();
			for (int i = project.Playlists.Count + 1; name == null; i++)
				if (project.Playlists.All (l => l.Name != "Lista " + i))
					name = "Lista " + i;
			var list = new Playlist { Name = name };
			project.Playlists.Add (list);
			return list;
		}

		[RelayCommand]
		void Create ()
		{
			var list = NewList (NewName);
			NewName = "";
			save ();
			Refresh ();
			Selected = list;
			Message = null;
		}

		[RelayCommand]
		void DeleteList ()
		{
			if (Selected == null)
				return;
			if (!ConfirmingDelete) {
				ConfirmingDelete = true;
				return;
			}
			ConfirmingDelete = false;
			project.Playlists.Remove (Selected);
			Message = null;
			save ();
			Refresh ();
		}

		/// <summary>Añade el evento seleccionado en la línea temporal.</summary>
		[RelayCommand]
		void AddSelected ()
		{
			var e = selectedEvent ();
			if (e == null)
				Message = "Selecciona antes un evento en la línea temporal.";
			else
				Add (e);
		}

		/// <summary>Añade un evento a la lista abierta (si no hay ninguna, crea una).</summary>
		public bool Add (TimelineEvent e)
		{
			var clip = ClipExportViewModel.SegmentOf (project, e);
			if (clip == null) {
				Message = "Ese evento no tiene duración: no se puede ver como clip.";
				return false;
			}
			var list = Selected ?? NewList (null);
			list.Elements.Add (ClipExportViewModel.ToElement (clip));
			save ();
			Refresh ();
			Selected = list;
			Message = "Añadido a «" + list.Name + "»: " + clip.Title;
			return true;
		}

		void Move (PlaylistRow row, int by)
		{
			int i = Selected?.Elements.IndexOf (row?.Element) ?? -1, to = i + by;
			if (i < 0 || to < 0 || to >= Selected.Elements.Count)
				return;
			Selected.Elements.RemoveAt (i);
			Selected.Elements.Insert (to, row.Element);
			save ();
			ReadRows ();
		}

		[RelayCommand] void Up (PlaylistRow row) => Move (row, -1);
		[RelayCommand] void Down (PlaylistRow row) => Move (row, 1);

		[RelayCommand]
		void Remove (PlaylistRow row)
		{
			if (Selected == null || row == null || !Selected.Elements.Remove (row.Element))
				return;
			save ();
			ReadRows ();
		}

		/// <summary>Reproduce la lista entera.</summary>
		[RelayCommand]
		void Play () => PlayFrom (0);

		/// <summary>Reproduce la lista desde esa jugada.</summary>
		[RelayCommand]
		void PlayRow (PlaylistRow row) => PlayFrom (Rows.IndexOf (row));

		void PlayFrom (int index)
		{
			if (player == null || index < 0 || index >= Rows.Count)
				return;
			var clips = ClipExportViewModel.SegmentsOf (Selected).Skip (index).ToList ();
			var from = Rows.Skip (index).ToList ();
			// PlayClips corta antes la lista en marcha y avisa con null: los datos nuevos se ponen después de eso
			player.StopClips ();
			playing = clips;
			playingRows = from;
			player.PlayClips (clips);
		}

		void OnClipStarted (ClipSegment clip)
		{
			// Por referencia: dos jugadas iguales en la lista son iguales como dato
			int i = clip == null ? -1 : playing.FindIndex (c => ReferenceEquals (c, clip));
			foreach (var r in Rows.Concat (playingRows))
				r.Current = false;
			if (i >= 0)
				playingRows [i].Current = true;
		}
	}
}
