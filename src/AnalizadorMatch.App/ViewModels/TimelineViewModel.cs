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
using CommunityToolkit.Mvvm.ComponentModel;
using AnalizadorMatch.Core.Store;

namespace AnalizadorMatch.App.ViewModels
{
	/// <summary>Uno de los 3 niveles de la pista única.</summary>
	public class TrackViewModel
	{
		public List<TimelineEvent> Events { get; } = new List<TimelineEvent> ();
		/// <summary>Color y nombre de la categoría de cada evento.</summary>
		public Dictionary<TimelineEvent, (string Color, string Name)> Labels { get; } = new Dictionary<TimelineEvent, (string, string)> ();
	}

	/// <summary>
	/// Línea temporal de pista única con 3 niveles: los eventos se colocan en el primer nivel
	/// libre, así los que se solapan quedan escalonados. Coloreados por categoría.
	/// </summary>
	public partial class TimelineViewModel : ObservableObject
	{
		readonly Project project;
		readonly Dictionary<EventType, (string, string)> style;
		readonly System.Action<Project> save;

		public TimelineViewModel (Project project, List<TagButtonViewModel> buttons, System.Action<Project> save = null)
		{
			this.project = project;
			this.save = save;
			style = buttons.GroupBy (b => b.Button.EventType).ToDictionary (g => g.Key, g => (g.First ().Color, g.First ().Name));
			Refresh ();
		}

		/// <summary>Niveles fijos de la pista única.</summary>
		public const int LEVELS = 3;

		public List<TrackViewModel> Tracks { get; } = new List<TrackViewModel> ();

		[ObservableProperty] int version;

		[ObservableProperty] double zoom = 4;

		/// <summary>Evento seleccionado en la línea temporal (clic).</summary>
		[ObservableProperty] TimelineEvent selected;

		/// <summary>Borra el evento seleccionado y guarda.</summary>
		public bool DeleteSelected ()
		{
			if (Selected == null)
				return false;
			project.RemoveEvents (new List<TimelineEvent> { Selected });
			Selected = null;
			save?.Invoke (project);
			Refresh ();
			return true;
		}

		/// <summary>Nivel y momento del último evento creado (para desplazar la vista hasta él).</summary>
		public (int Track, double Ms) LastAdded { get; private set; } = (-1, 0);

		/// <summary>Pide a la vista que muestre el evento recién creado.</summary>
		public event System.Action RevealRequested;

		public void Added (EventType type, double ms)
		{
			Refresh ();
			var ev = project.Timeline.LastOrDefault (e => e.EventType == type);
			LastAdded = ev == null ? (-1, ms) : (Tracks.FindIndex (t => t.Events.Contains (ev)), ev.Start.MSeconds);
			Version++;
			RevealRequested?.Invoke ();
		}

		public void Refresh ()
		{
			Tracks.Clear ();
			for (int i = 0; i < LEVELS; i++)
				Tracks.Add (new TrackViewModel ());
			foreach (var e in project.Timeline.Where (e => !(e is StatEvent)).OrderBy (e => e.Start.MSeconds).ThenBy (e => e.Stop.MSeconds)) {
				// Primer nivel libre; si los 3 están ocupados, el que antes queda libre (se dibuja encima)
				var lane = Tracks.FirstOrDefault (t => t.Events.Count == 0 || t.Events [t.Events.Count - 1].Stop.MSeconds <= e.Start.MSeconds)
					?? Tracks.OrderBy (t => t.Events [t.Events.Count - 1].Stop.MSeconds).First ();
				lane.Events.Add (e);
				var st = style.TryGetValue (e.EventType, out var st0) ? st0 : (e.EventType.Color.ToRGBString (false), e.EventType.Name);
				if (e.Players?.Count > 0)
					st.Item2 += " · " + string.Join (",", e.Players.Select (pl => pl.Number));
				lane.Labels [e] = st;
			}
			Version++;
		}

		/// <summary>Un evento se ha movido o redimensionado: guardar y recolocar niveles.</summary>
		public void EventEdited (TimelineEvent e)
		{
			save?.Invoke (project);
			Refresh ();
		}
	}
}
