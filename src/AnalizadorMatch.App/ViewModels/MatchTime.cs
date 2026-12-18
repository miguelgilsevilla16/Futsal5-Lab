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
using AnalizadorMatch.Core.Store;

namespace AnalizadorMatch.App.ViewModels
{
	/// <summary>
	/// Tiempo de partido en un instante del vídeo: parte (1, 2…) y tiempo jugado en ella, a partir de las partes marcadas a mano
	/// o detectadas en el marcador, los cambios de segundo leídos del reloj del pabellón o, si no hay, las paradas marcadas.
	/// Da también el minuto de partido ascendente (0–20 la 1ª parte, 20–40 la 2ª), aunque el marcador cuente hacia atrás.
	/// </summary>
	public static class MatchTime
	{
		public const string STOPS = "Reloj parado";
		const int LATE_MARK_MS = 1500;

		/// <param name="Period">Número de parte del partido (1, 2…), contando la parte con la que empieza el vídeo.</param>
		/// <param name="Name">Nombre de la parte marcada a mano, o null si se ha detectado en el marcador.</param>
		/// <param name="ElapsedMs">Tiempo jugado en la parte hasta ese instante (0…duración de la parte).</param>
		/// <param name="RawMs">Tiempo leído del reloj o del vídeo, sin el ajuste del minuto de partido (lo usa el marcador).</param>
		public record Moment (int Period, string Name, int Start, int? Stop, int ElapsedMs, int? RawMs = null);

		/// <summary>Duración de cada parte en ms (20 min si no se ha indicado otra).</summary>
		public static int PeriodMs (Project p)
		{
			int min = p?.Description?.PeriodMinutes ?? 20;
			return (min >= 1 && min <= 60 ? min : 20) * 60000;
		}

		/// <summary>Parte del partido con la que empieza el vídeo: 2 si el vídeo es solo la 2ª parte.</summary>
		public static int FirstPeriod (Project p) => p?.Description?.VideoPart == 2 ? 2 : 1;

		/// <summary>Paradas del reloj marcadas: intervalos [inicio, fin) en ms de vídeo; la abierta llega hasta «until».</summary>
		public static List<(int Start, int Stop)> Stops (Project p, int until) =>
			(p.Timers?.FirstOrDefault (t => t.Name == STOPS)?.Nodes ?? new List<TimeNode> ()).Where (n => n.Start != null)
				.Select (n => (n.Start.MSeconds, n.Stop?.MSeconds ?? until)).ToList ();

		/// <summary>Tiempo de juego (ms) entre start y t descontando las paradas del reloj.</summary>
		public static int PlayTime (int start, int t, IEnumerable<(int Start, int Stop)> stops)
		{
			int total = Math.Max (0, t - start);
			foreach (var (s, e) in stops) {
				int a = Math.Max (s, start), b = Math.Min (e, t);
				if (b > a)
					total -= b - a;
			}
			return Math.Max (0, total);
		}

		/// <summary>Segundos que ha corrido el reloj del pabellón entre start y t: cambios de segundo (ordenados) en (start, t].</summary>
		public static int SecondsElapsed (List<int> ticks, int start, int t)
		{
			int Count (int x)
			{
				int lo = 0, hi = ticks.Count;
				while (lo < hi) {
					int mid = (lo + hi) / 2;
					if (ticks [mid] <= x)
						lo = mid + 1;
					else
						hi = mid;
				}
				return lo;
			}
			// Al marcar el inicio a mano se suele llegar un poco tarde: el primer cambio de segundo puede estar justo antes de la marca
			return Math.Max (0, Count (t) - Count (start - LATE_MARK_MS));
		}

		/// <summary>Hay crono configurado pero no se han leído sus cambios de segundo: el minutaje no se puede calcular.</summary>
		public static bool ClockPending (Project p) =>
			p?.Scoreboard is ScoreboardInfo sb && !sb.NoClock && (sb.Ticks == null || sb.Ticks.Count == 0);

		/// <summary>Seguimiento del último minuto de la parte que empieza en periodStart, si se analizó.</summary>
		public static LastMinuteTrack Track (Project p, int periodStart) =>
			p.Scoreboard?.LastMinutes?.FirstOrDefault (m => m != null && Math.Abs ((long)m.PeriodStartMs - periodStart) <= LATE_MARK_MS);

		/// <summary>Parte y tiempo jugado en el instante t del vídeo, o null antes del inicio de la primera parte.</summary>
		public static Moment At (Project project, int t)
		{
			int first = FirstPeriod (project), periodMs = PeriodMs (project);
			(string Name, int Number, int Start, int? Stop)? per = null;
			// Partes marcadas a mano (tienen prioridad)
			foreach (var p in (project.Periods ?? new List<Period> ()).OrderBy (p => p.Nodes?.FirstOrDefault ()?.Start?.MSeconds ?? int.MaxValue)) {
				var n = p.Nodes?.FirstOrDefault ();
				if (n?.Start != null && t >= n.Start.MSeconds)
					per = (p.Name, int.TryParse (p.Name, out int k) ? k : first, n.Start.MSeconds, n.Stop?.MSeconds);
			}
			var sb = project.Scoreboard;
			bool clock = sb != null && !sb.NoClock;
			if (per == null && clock && sb.StartMs is int sm && t >= sm) {
				// Partes detectadas en el marcador del vídeo
				per = (null, first, sm, null);
				var ps = sb.PeriodStarts;
				if (ps != null)
					for (int i = 1; i < ps.Count; i++)
						if (t >= ps [i])
							per = (null, first + i, ps [i], null);
			}
			if (per == null)
				return null;
			var v = per.Value;
			int upto = v.Stop.HasValue ? Math.Min (t, v.Stop.Value) : t;
			var ticks = sb?.Ticks;
			int ms = clock && ticks != null && ticks.Count > 0
				? 1000 * SecondsElapsed (ticks, v.Start, upto)   // cambios de segundo reales leídos del reloj del pabellón
				: PlayTime (v.Start, upto, Stops (project, t));
			// Último minuto medido en décimas
			var track = clock ? Track (project, v.Start) : null;
			int raw = ms;
			bool readings = clock && ticks != null && ticks.Count > 0;
			if (track != null && upto >= track.MinuteMs && track.RemainingMs (upto) is int rem)
				ms = periodMs - rem;
			else if (readings && track?.ClipInitialSeconds is int initial && initial >= 60 && initial * 1000 <= periodMs)
				// Mismo valor que muestra el marcador: el crono empieza en «initial» y baja con el tiempo leído
				ms = periodMs - (initial * 1000 - ms);
			return new Moment (v.Number, v.Name, v.Start, v.Stop, Math.Clamp (ms, 0, periodMs), Math.Clamp (raw, 0, periodMs));
		}

		/// <summary>Minuto de partido ascendente (p. ej. 23:15 en la 2ª parte), o "" si el instante es anterior al inicio.</summary>
		public static string Minute (Project project, int t)
		{
			var m = At (project, t);
			if (m == null)
				return "";
			int total = (m.Period - 1) * PeriodMs (project) + m.ElapsedMs;
			return string.Format ("{0:00}:{1:00}", total / 60000, total / 1000 % 60);
		}

		/// <summary>Minuto de partido del momento de un evento.</summary>
		public static string Minute (Project project, TimelineEvent e) => Minute (project, (e.EventTime ?? e.Start).MSeconds);
	}
}
