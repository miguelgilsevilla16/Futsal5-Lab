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
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;

namespace AnalizadorMatch.App.ViewModels
{
	public partial class TagButtonViewModel : ObservableObject
	{
		public TagButtonViewModel (EventButton button, IRelayCommand<TagButtonViewModel> tag)
		{
			Button = button;
			Tag = tag;
		}

		public EventButton Button { get; }
		public IRelayCommand<TagButtonViewModel> Tag { get; }
		public string Name => Button.Name;
		public string Color => "#" + Button.BackgroundColor.ToRGBString (false).TrimStart ('#');
		public string Key => Button.HotKey != null && Button.HotKey.Defined ?
			Button.HotKey.ToString ().Replace ("<Shift_L>+", "⇧").Replace ("<Control_L>+", "Ctrl+").Replace ("<Alt_L>+", "Alt+").ToUpperInvariant () : "";

		[ObservableProperty] int count;

		public string CountText => Count == 1 ? "1 evento" : Count + " eventos";

		partial void OnCountChanged (int value) => OnPropertyChanged (nameof (CountText));
	}

	/// <summary>Panel de etiquetado: un botón por categoría del panel del proyecto.</summary>
	public partial class TaggingViewModel : ObservableObject
	{
		readonly Project project;
		readonly Func<Time> currentTime;
		readonly Action<Project> save;

		public TaggingViewModel (Project project, Func<Time> currentTime, Action<Project> save)
		{
			this.project = project;
			this.currentTime = currentTime;
			this.save = save;
			Buttons = project.Dashboard.List.OfType<EventButton> ()
				.Select (b => new TagButtonViewModel (b, TagCommand)).ToList ();
			foreach (var b in Buttons)
				b.Count = project.EventsByType (b.Button.EventType).Count;
		}

		public string Title => project.Dashboard.Name;

		/// <summary>Recalcula los contadores de los botones (tras borrar eventos).</summary>
		public void Recount ()
		{
			foreach (var b in Buttons)
				b.Count = project.EventsByType (b.Button.EventType).Count;
		}

		public List<TagButtonViewModel> Buttons { get; }

		[ObservableProperty] string lastEvent;

		/// <summary>Último evento creado (para deshacer).</summary>
		public TimelineEvent LastAdded { get; private set; }

		/// <summary>Se lanza tras crear un evento (la línea temporal se actualiza).</summary>
		public event System.Action<AnalizadorMatch.Core.Store.EventType, double> EventAdded;

		/// <summary>Crea un evento en la posición actual: [pos - antes, pos + después].</summary>
		[RelayCommand]
		void Tag (TagButtonViewModel b)
		{
			Time pos = currentTime ();
			EventButton btn = b.Button;
			Time start = new Time (Math.Max (0, pos.MSeconds - (btn.Start?.MSeconds ?? 0)));
			Time stop = new Time (pos.MSeconds + (btn.Stop?.MSeconds ?? 0));
			LastAdded = project.AddEvent (btn.EventType, start, stop, pos, null,
				(btn as ScoreButton)?.Score, (btn as PenaltyCardButton)?.PenaltyCard);
			save (project);
			b.Count = project.EventsByType (btn.EventType).Count;
			LastEvent = btn.Name + " · " + pos.ToMSecondsString ();
			EventAdded?.Invoke (btn.EventType, pos.MSeconds);
		}

		/// <summary>Atajo de teclado del panel (keyvals de GDK, como el Programa A).</summary>
		public bool TryTagByKey (HotKey key)
		{
			// En los ficheros del Programa A «sin modificador» aparece como 0 o como -1.
			int Mod (int m) => m <= 0 ? -1 : m;
			var b = Buttons.FirstOrDefault (x => x.Button.HotKey != null && x.Button.HotKey.Defined &&
			        x.Button.HotKey.Key == key.Key && Mod (x.Button.HotKey.Modifier) == Mod (key.Modifier));
			if (b == null)
				return false;
			Tag (b);
			return true;
		}
	}
}
