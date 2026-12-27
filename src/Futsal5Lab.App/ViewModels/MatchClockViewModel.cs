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
using Futsal5Lab.App.Scoreboard;
using Futsal5Lab.Core.Store;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>
	/// Marcador del partido calculado a partir de los datos del proyecto, sincronizado con el vídeo:
	/// minuto de juego (tiempo corrido o efectivo si se marcan paradas del reloj), parte, goles y faltas.
	/// Las paradas del reloj se guardan como Timer «Reloj parado» (Project.Timers, formato del Programa A).
	/// </summary>
	public partial class MatchClockViewModel : ObservableObject
	{
		public const string STOPS = "Reloj parado";

		/// <summary>Duración de cada parte en fútbol sala; con marcador en el vídeo el reloj cuenta hacia atrás desde aquí.</summary>
		public const int PERIOD_MS = 20 * 60 * 1000;

		readonly Project project;
		readonly Func<int> position;
		readonly Action changed;

		public MatchClockViewModel (Project project, Func<int> position, Action changed)
		{
			this.project = project;
			this.position = position;
			this.changed = changed;
			Update ();
		}

		[ObservableProperty] string clock = "--:--";
		[ObservableProperty] string periodText = "Sin parte";
		[ObservableProperty] string score = "0 – 0";
		[ObservableProperty] int foulsLocal;
		[ObservableProperty] int foulsVisitor;
		[ObservableProperty] bool localWarning;
		[ObservableProperty] bool visitorWarning;
		[ObservableProperty] bool stopped;
		[ObservableProperty] string stopLabel = "Parar reloj";

		public string LocalName => project.LocalTeamTemplate?.TeamName ?? "Local";
		public string VisitorName => project.VisitorTeamTemplate?.TeamName ?? "Visitante";
		Avalonia.Media.Imaging.Bitmap localShield, visitorShield;
		public Avalonia.Media.Imaging.Bitmap LocalShield => localShield ??= Images.ToBitmap (project.LocalTeamTemplate?.Shield);
		public Avalonia.Media.Imaging.Bitmap VisitorShield => visitorShield ??= Images.ToBitmap (project.VisitorTeamTemplate?.Shield);

		/// <summary>Ha cambiado la plantilla de un equipo: nombre y escudo.</summary>
		public void TeamsChanged ()
		{
			localShield = visitorShield = null;
			foreach (string n in new [] { nameof (LocalName), nameof (VisitorName), nameof (LocalShield), nameof (VisitorShield) })
				OnPropertyChanged (n);
		}

		Timer StopTimer => project.Timers.FirstOrDefault (t => t.Name == STOPS);

		public static int PlayTime (int start, int t, IEnumerable<(int Start, int Stop)> stops) => MatchTime.PlayTime (start, t, stops);

		public static int SecondsElapsed (List<int> ticks, int start, int t) => MatchTime.SecondsElapsed (ticks, start, t);

		const int LATE_MARK_MS = 1500;

		// 1:00 hasta el primer decremento. Nunca adelantar 00.0 cuando aún queda tiempo.
		public static string DisplayTime (ScoreboardInfo info, int periodStart, int at, int elapsed, int periodMs = PERIOD_MS)
		{
			if (info == null || info.NoClock)
				return StatRow.Fmt (elapsed);
			var track = info.LastMinutes?.FirstOrDefault (m => m != null &&
				Math.Abs ((long)m.PeriodStartMs - periodStart) <= LATE_MARK_MS);
			if (track != null && at >= track.MinuteMs) {
				int? remaining = track.RemainingMs (at);
				if (!remaining.HasValue)
					return at == track.MinuteMs ? StatRow.Fmt (60000) : "--.-";
				int tenths = (remaining.Value + 99) / 100;
				if (tenths < 600)
					return (tenths / 10).ToString ("D2", System.Globalization.CultureInfo.InvariantCulture)
						+ "." + (tenths % 10).ToString (System.Globalization.CultureInfo.InvariantCulture);
				return StatRow.Fmt (60000);
			}
			if (track?.ClipInitialSeconds is int initial && initial >= 60 && initial * 1000 <= periodMs)
				return StatRow.Fmt (Math.Max (60000, initial * 1000 - elapsed));
			return StatRow.Fmt (Math.Max (0, periodMs - elapsed));
		}

		byte [] thumbSource;
		[ObservableProperty] Avalonia.Media.Imaging.Bitmap clockThumb;

		// Decodifica la miniatura solo cuando cambia el PNG guardado (Update se llama muy a menudo)
		void RefreshThumb ()
		{
			var png = project.Scoreboard?.CropPng;
			if (ReferenceEquals (png, thumbSource))
				return;
			thumbSource = png;
			ClockThumb = png == null ? null : new Avalonia.Media.Imaging.Bitmap (new System.IO.MemoryStream (png));
		}

		public void Update ()
		{
			RefreshThumb ();
			int t = position ();
			Stopped = StopTimer?.Nodes.LastOrDefault () is TimeNode last && last.Stop == null;
			StopLabel = Stopped ? "Reanudar reloj" : "Parar reloj";
			bool countdown = project.Scoreboard != null && !project.Scoreboard.NoClock;
			int periodMs = MatchTime.PeriodMs (project);
			var m = MatchTime.At (project, t);
			HasTicks = countdown && project.Scoreboard.Ticks?.Count > 0;
			CanNudge = HasTicks && m != null &&
				!(MatchTime.Track (project, m.Start) is LastMinuteTrack track && t >= track.MinuteMs);
			// Marcador del vídeo: antes del inicio de la parte el reloj se queda en 20:00.
			// Marcar el inicio (cuando el reloj del pabellón empieza a correr) lo pone en marcha hacia atrás.
			if (m == null) {
				Clock = countdown ? StatRow.Fmt (periodMs) : "--:--";
				PeriodText = "Antes del saque"; // el botón de la parte, al lado, dice qué marcar
				FoulsLocal = FoulsVisitor = 0;
			} else {
				int upto = m.Stop.HasValue ? Math.Min (t, m.Stop.Value) : t;
				Clock = countdown ? DisplayTime (project.Scoreboard, m.Start, upto, m.RawMs ?? m.ElapsedMs, periodMs) : StatRow.Fmt (m.ElapsedMs);
				PeriodText = m.Period + "ª parte";
				// Faltas acumuladas de la parte actual hasta este momento
				bool auto = m.Name == null;
				var inPeriod = project.Timeline.Where (e => PeriodsViewModel.PeriodOf (project, e) == m.Name && (e.EventTime ?? e.Start).MSeconds >= (auto ? m.Start : 0) && (e.EventTime ?? e.Start).MSeconds <= t).ToList ();
				FoulsLocal = inPeriod.Count (e => e.EventType.Name == "Falta cometida");
				FoulsVisitor = inPeriod.Count (e => e.EventType.Name == "Falta recibida");
			}
			// Marcador: goles hasta el momento actual
			var upTo = project.Timeline.Where (e => (e.EventTime ?? e.Start).MSeconds <= t).ToList ();
			Score = upTo.Count (e => e.EventType.Name == "Gol a favor") + " – " + upTo.Count (e => e.EventType.Name == "Gol en contra");
			LocalWarning = FoulsLocal >= 5;
			VisitorWarning = FoulsVisitor >= 5;
		}

		/// <summary>
		/// Corrige la reanudación de la parada que contiene la posición actual: el usuario pone el vídeo en el fotograma donde el
		/// reloj vuelve a contar. Solo actúa si el reloj tiene cambios medidos (ticks) y hay una parada en ese punto.
		/// </summary>
		[RelayCommand]
		void ResumeHere ()
		{
			var sb = project.Scoreboard;
			if (sb?.Ticks == null || sb.Ticks.Count == 0)
				return;
			sb.Ticks = ClockCorrection.FixResume (sb.Ticks, position ());
			Update ();
			changed ();
		}

		/// <summary>Hay cambios de segundo leídos del marcador: se ofrecen los botones −1 s / +1 s.</summary>
		[ObservableProperty] bool hasTicks;

		/// <summary>Se puede corregir en este punto (parte empezada y fuera del último minuto, que se mide aparte en décimas).</summary>
		[ObservableProperty]
		[NotifyCanExecuteChangedFor (nameof (OneSecondLessCommand), nameof (OneSecondMoreCommand))]
		bool canNudge;

		// Primer cambio de segundo que cuenta en la parte que empieza en start (mismo margen que SecondsElapsed)
		static bool InPeriod (int tick, int start) => tick > start - LATE_MARK_MS;

		/// <summary>El marcador del pabellón pone un segundo menos que la app: se añade un cambio en este punto.</summary>
		[RelayCommand (CanExecute = nameof (CanNudge))]
		void OneSecondLess () => Nudge ((ticks, start, t) => {
			int i = ticks.BinarySearch (t);
			ticks.Insert (i < 0 ? ~i : i, t);
		});

		/// <summary>El marcador pone un segundo más que la app: se quita el último cambio anterior a este punto.</summary>
		[RelayCommand (CanExecute = nameof (CanNudge))]
		void OneSecondMore () => Nudge ((ticks, start, t) => {
			int i = ticks.FindLastIndex (k => k <= t);
			if (i >= 0 && InPeriod (ticks [i], start))
				ticks.RemoveAt (i);
		});

		void Nudge (Action<List<int>, int, int> fix)
		{
			int t = position ();
			var m = MatchTime.At (project, t);
			var ticks = project.Scoreboard?.Ticks?.OrderBy (k => k).ToList ();
			if (m == null || ticks == null || !InPeriod (t, m.Start))
				return;
			fix (ticks, m.Start, t);
			project.Scoreboard.Ticks = ticks;
			Update ();
			changed ();
		}

		/// <summary>Parar/reanudar el reloj en la posición actual del vídeo.</summary>
		[RelayCommand]
		void ToggleStop ()
		{
			int t = position ();
			var timer = StopTimer;
			if (timer == null)
				project.Timers.Add (timer = new Timer { Name = STOPS });
			var last = timer.Nodes.LastOrDefault ();
			if (last != null && last.Stop == null) {
				if (t <= last.Start.MSeconds)
					timer.CancelCurrent ();
				else
					last.Stop = new Time (t);
			} else {
				timer.Nodes.Add (new TimeNode { Name = STOPS, Start = new Time (t) });
			}
			Update ();
			changed ();
		}
	}
}
