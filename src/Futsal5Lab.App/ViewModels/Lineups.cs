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
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Core.Store.Templates;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Minutos, +/− y goles con un jugador (o un quinteto) en pista.</summary>
	public class OnCourtRow
	{
		public string Label { get; set; }
		public int Ms { get; set; }
		public int For { get; set; }
		public int Against { get; set; }
		public string Minutes => string.Format ("{0}:{1:00}", Ms / 60000, Ms / 1000 % 60);
		public string PlusMinus => (For - Against) > 0 ? "+" + (For - Against) : (For - Against).ToString ();
	}

	/// <summary>
	/// Quién está en pista en cada momento del vídeo. Se guarda como cambios sueltos (SubstitutionEvent del Programa A
	/// con solo In = entra o solo Out = sale) en la línea de tiempo del proyecto: el quinteto inicial son cinco «entra»
	/// en el saque. Los minutos se cuentan con el minuto de partido (MatchTime), así que respetan las paradas del reloj.
	/// </summary>
	public static class Lineups
	{
		public const string GOAL_FOR = "Gol a favor", GOAL_AGAINST = "Gol en contra";
		public const int ON_COURT = 5;

		/// <summary>Eventos del rival: no los protagoniza ningún jugador nuestro, así que no se asignan jugadores.</summary>
		public static bool IsRival (TimelineEvent e) =>
			e?.EventType?.Name is "Tiro rival" or "Tiro a puerta rival" or GOAL_AGAINST or RIVAL_EXPULSION;

		public const string YELLOW = "Amarilla", SECOND_YELLOW = "Doble amarilla", RED = "Roja", RIVAL_EXPULSION = "Expulsión rival";
		/// <summary>Tiempo de partido con uno menos tras una expulsión (reglas de fútbol sala).</summary>
		public const int PENALTY_MS = 120000;

		/// <summary>Tarjeta a un jugador nuestro (amarilla, doble amarilla o roja): se le asigna siempre el jugador.</summary>
		public static bool IsCard (EventType t) => t?.Name is YELLOW or SECOND_YELLOW or RED;

		/// <summary>Expulsión de un jugador nuestro: doble amarilla o roja.</summary>
		public static bool IsExpulsion (TimelineEvent e) => e?.EventType?.Name is SECOND_YELLOW or RED;

		static int At (TimelineEvent e) => (e.EventTime ?? e.Start).MSeconds;

		/// <summary>Expulsiones del equipo indicado (local: doble amarilla o roja; visitante: «Expulsión rival»), por orden de tiempo.</summary>
		static List<TimelineEvent> Expulsions (Project p, bool visitor) =>
			p.Timeline.Where (e => !(e is StatEvent) && (visitor ? e.EventType?.Name == RIVAL_EXPULSION : IsExpulsion (e)))
				.OrderBy (At).ToList ();

		/// <summary>¿Expulsado antes de t (o en t)? Ya no puede volver a pista.</summary>
		public static bool Expelled (Project p, Player pl, int t) =>
			Expulsions (p, false).Any (e => At (e) <= t && (e.Players?.Any (x => x.ID == pl.ID) ?? false));

		/// <summary>Instante del vídeo en que se cumplen 2 minutos de partido desde t0 (con crono descuenta las paradas).</summary>
		public static int PenaltyEnd (Project p, int t0)
		{
			int end = End (p);
			if (MatchTime.ClockPending (p))
				return Math.Min (end, t0 + PENALTY_MS);
			int target = MatchMs (p, t0) + PENALTY_MS;
			int lo = t0, hi = end;
			if (MatchMs (p, hi) < target)
				return hi;
			while (hi - lo > 1) {
				int mid = lo + (hi - lo) / 2;
				if (MatchMs (p, mid) >= target)
					hi = mid;
				else
					lo = mid;
			}
			return hi;
		}

		/// <summary>
		/// Tramos con uno menos del equipo indicado: desde la expulsión hasta 2 minutos de partido después o hasta que
		/// el rival marca (lo que antes ocurra).
		/// </summary>
		public static List<(int From, int To)> Penalties (Project p, bool visitor)
		{
			string concede = visitor ? GOAL_FOR : GOAL_AGAINST;
			var goals = p.Timeline.Where (e => !(e is StatEvent) && e.EventType?.Name == concede).Select (At).OrderBy (x => x).ToList ();
			return Expulsions (p, visitor).Select (e => {
				int from = At (e), to = PenaltyEnd (p, from);
				int goal = goals.FirstOrDefault (g => g > from && g <= to, -1);
				return (from, goal >= 0 ? goal : to);
			}).ToList ();
		}

		/// <summary>Tramo con uno menos activo en t, o null.</summary>
		public static (int From, int To)? PenaltyAt (Project p, bool visitor, int t)
		{
			foreach (var x in Penalties (p, visitor))
				if (t >= x.From && t < x.To)
					return x;
			return null;
		}

		/// <summary>Tiempo de partido con uno menos del equipo indicado y goles a favor y en contra del local en ese tiempo.</summary>
		public static OnCourtRow ShortHanded (IEnumerable<(Project P, int EndMs)> projects, bool visitor)
		{
			var r = new OnCourtRow { Label = visitor ? "Superioridad (expulsión rival)" : "Inferioridad (expulsión)" };
			foreach (var (p, end) in projects) {
				if (MatchTime.ClockPending (p))
					continue;
				var goals = Goals (p).ToList ();
				foreach (var (from, to0) in Penalties (p, visitor)) {
					int to = Math.Min (to0, end);
					r.Ms += Math.Max (0, MatchMs (p, to) - MatchMs (p, from));
					var g = goals.Where (e => At (e) > from && At (e) <= to).ToList ();
					r.For += g.Count (e => e.EventType.Name == GOAL_FOR);
					r.Against += g.Count (e => e.EventType.Name == GOAL_AGAINST);
				}
			}
			return r;
		}

		static TeamType Side (bool visitor) => visitor ? TeamType.VISITOR : TeamType.LOCAL;

		public static List<SubstitutionEvent> Changes (Project p, bool visitor) =>
			p.Timeline.OfType<SubstitutionEvent> ().Where (s => s.Team == Side (visitor) && s.EventTime != null)
				.OrderBy (s => s.EventTime.MSeconds).ToList ();

		/// <summary>Jugadores en pista en el instante t (incluidos los cambios en t).</summary>
		public static List<Player> OnCourt (Project p, bool visitor, int t)
		{
			var court = new List<Player> ();
			foreach (var s in Changes (p, visitor).Where (s => s.EventTime.MSeconds <= t)) {
				if (s.Out != null)
					court.RemoveAll (x => x.ID == s.Out.ID);
				if (s.In != null && !court.Any (x => x.ID == s.In.ID))
					court.Add (s.In);
			}
			// El expulsado sale de pista en el instante de la tarjeta (se deduce del evento: si se borra la tarjeta, vuelve)
			if (!visitor)
				court.RemoveAll (x => Expelled (p, x, t));
			return court;
		}

		/// <summary>
		/// Entra o sale un jugador en t: si está en pista sale, si no entra. Un segundo clic sobre el mismo jugador
		/// en el mismo instante (±1 s) deshace el anterior en lugar de añadir otro cambio.
		/// </summary>
		public static void Toggle (Project p, bool visitor, Player player, int t)
		{
			var same = Changes (p, visitor).LastOrDefault (s => Math.Abs (s.EventTime.MSeconds - t) <= 1000 &&
				(s.In?.ID == player.ID || s.Out?.ID == player.ID));
			if (same != null) {
				p.Timeline.Remove (same);
				return;
			}
			bool on = OnCourt (p, visitor, t).Any (x => x.ID == player.ID);
			p.Timeline.Add (new SubstitutionEvent {
				EventType = p.SubstitutionsEventType, Team = Side (visitor), EventTime = new Time (t),
				In = on ? null : player, Out = on ? player : null, Reason = SubstitutionReason.PlayersSubstitution
			});
		}

		/// <summary>
		/// Cambia la plantilla de un partido ya creado sin perder lo marcado. Un jugador sigue siendo el mismo si es el mismo de
		/// la plantilla, o si coincide el dorsal y se llama igual o aún era «Jugador N». Los que ya no están pero tienen algo
		/// marcado se conservan.
		/// </summary>
		public static void ReplaceRoster (Project p, bool visitor, Team fresh)
		{
			var team = visitor ? p.VisitorTeamTemplate : p.LocalTeamTemplate;
			var old = team.List.ToList ();
			bool Generic (Player x) => System.Text.RegularExpressions.Regex.IsMatch ((x.Name ?? "").Trim (), @"^(Jugador|Player) \d+$") && string.IsNullOrWhiteSpace (x.LastName);
			string Full (Player x) => (x.Name + " " + x.LastName).Trim ();
			var list = new List<Player> ();
			var now = new Dictionary<Guid, Player> ();
			var pending = fresh.List.ToList ();
			void Match (Func<Player, Player, bool> same)
			{
				foreach (var f in pending.ToList ()) {
					var o = old.FirstOrDefault (x => same (x, f));
					if (o == null)
						continue;
					old.Remove (o);
					pending.Remove (f);
					now [f.ID] = o;
				}
			}
			Match ((o, f) => o.ID == f.ID);
			Match ((o, f) => o.Number == f.Number && (Generic (o) || string.Equals (Full (o), Full (f), StringComparison.OrdinalIgnoreCase)));
			foreach (var f in fresh.List) {
				if (!now.TryGetValue (f.ID, out var o)) {
					list.Add (f);
					continue;
				}
				Copy (f, o);
				list.Add (o);
			}
			var inEvents = p.Timeline.SelectMany (e => (e.Players ?? new List<Player> ())
				.Concat (e is SubstitutionEvent s ? new [] { s.In, s.Out } : new Player [0])).Where (x => x != null).ToList ();
			list.AddRange (old.Where (o => inEvents.Any (x => x.ID == o.ID)));
			// Los eventos llevan su propia referencia al jugador: mismo nombre y dorsal que en la plantilla
			foreach (var x in inEvents) {
				var m = list.FirstOrDefault (l => l.ID == x.ID);
				if (m != null && !ReferenceEquals (m, x))
					Copy (m, x);
			}
			team.List.Clear ();
			team.List.AddRange (list);
			team.TeamName = fresh.TeamName;
			team.Shield = fresh.Shield;
			if (p.Description != null) {
				if (visitor)
					p.Description.VisitorName = fresh.TeamName;
				else
					p.Description.LocalName = fresh.TeamName;
			}
		}

		static void Copy (Player from, Player to)
		{
			to.Number = from.Number;
			to.Name = from.Name;
			to.LastName = from.LastName;
			to.Position = from.Position;
			to.Photo = from.Photo;
		}

		/// <summary>Tiempo de partido acumulado (ms) en t: 0 antes del saque de la 1ª parte, 20:00 al empezar la 2ª…</summary>
		public static int MatchMs (Project p, int t)
		{
			var m = MatchTime.At (p, t);
			int period = MatchTime.PeriodMs (p);
			return m == null ? (MatchTime.FirstPeriod (p) - 1) * period : (m.Period - 1) * period + m.ElapsedMs;
		}

		static string Key (Player pl) => pl.Number + "|" + pl.Name + "|" + pl.LastName;
		static string Label (Player pl) => (pl.Number + " · " + pl.Name + " " + pl.LastName).Trim ();

		/// <summary>Instantes del vídeo en que cambia el quinteto, más el final.</summary>
		static List<int> Cuts (Project p, bool visitor, int endMs) =>
			Changes (p, visitor).Select (s => s.EventTime.MSeconds).Concat (Expulsions (p, visitor).Select (At))
				.Append (endMs).Where (x => x <= endMs).Distinct ().OrderBy (x => x).ToList ();

		static IEnumerable<TimelineEvent> Goals (Project p) =>
			p.Timeline.Where (e => !(e is StatEvent) && (e.EventType?.Name == GOAL_FOR || e.EventType?.Name == GOAL_AGAINST));

		/// <summary>Tramos con el mismo quinteto: jugadores, tiempo jugado y goles a favor y en contra del equipo.</summary>
		public static List<(List<Player> Court, int Ms, int For, int Against, int From, int To)> Stints (Project p, bool visitor, int endMs)
		{
			var res = new List<(List<Player>, int, int, int, int, int)> ();
			// Con crono sin lecturas no hay minutos fiables: no se cuenta nada en lugar de contar tiempo de vídeo
			if (MatchTime.ClockPending (p))
				return res;
			var cuts = Cuts (p, visitor, endMs);
			var goals = Goals (p).ToList ();
			for (int i = 0; i + 1 < cuts.Count; i++) {
				int a = cuts [i], b = cuts [i + 1];
				var court = OnCourt (p, visitor, a);
				if (court.Count == 0)
					continue;
				int ms = Math.Max (0, MatchMs (p, b) - MatchMs (p, a));
				// Gol en (a, b]: el cambio en el mismo instante del gol cuenta para el quinteto que estaba en pista
				var g = goals.Where (e => (e.EventTime ?? e.Start).MSeconds > a && (e.EventTime ?? e.Start).MSeconds <= b).ToList ();
				int favor = g.Count (e => e.EventType.Name == GOAL_FOR), contra = g.Count (e => e.EventType.Name == GOAL_AGAINST);
				res.Add ((court, ms, visitor ? contra : favor, visitor ? favor : contra, a, b));
			}
			return res;
		}

		/// <summary>Minutos y +/− por jugador, sumando los proyectos indicados (p. ej. las dos partes de un partido).</summary>
		public static List<OnCourtRow> Players (IEnumerable<(Project P, int EndMs)> projects, bool visitor)
		{
			var rows = new Dictionary<string, OnCourtRow> ();
			foreach (var (p, end) in projects)
				foreach (var st in Stints (p, visitor, end))
					foreach (var pl in st.Court) {
						if (!rows.TryGetValue (Key (pl), out var r))
							rows [Key (pl)] = r = new OnCourtRow { Label = Label (pl) };
						r.Ms += st.Ms;
						r.For += st.For;
						r.Against += st.Against;
					}
			return rows.Values.OrderByDescending (r => r.Ms).ToList ();
		}

		/// <summary>Quintetos (exactamente cinco en pista) ordenados por minutos jugados juntos.</summary>
		public static List<OnCourtRow> Fives (IEnumerable<(Project P, int EndMs)> projects, bool visitor)
		{
			var rows = new Dictionary<string, OnCourtRow> ();
			foreach (var (p, end) in projects)
				foreach (var st in Stints (p, visitor, end).Where (s => s.Court.Count == ON_COURT)) {
					var sorted = st.Court.OrderBy (x => x.Number).ToList ();
					string key = string.Join (",", sorted.Select (Key));
					if (!rows.TryGetValue (key, out var r))
						rows [key] = r = new OnCourtRow { Label = string.Join (" · ", sorted.Select (x => x.Number.ToString ())) };
					r.Ms += st.Ms;
					r.For += st.For;
					r.Against += st.Against;
				}
			return rows.Values.Where (r => r.Ms > 0).OrderByDescending (r => r.Ms).ToList ();
		}

		/// <summary>Posición que marca al portero en la plantilla (campo Posición del Programa A).</summary>
		public const string GOALKEEPER = "Portero";

		/// <summary>¿Es portero según su posición en la plantilla? Acepta «Portero», «POR», «PT» y «Guardameta».</summary>
		public static bool IsGoalkeeper (Player p)
		{
			string pos = (p?.Position ?? "").Trim ().ToLowerInvariant ();
			return pos.StartsWith ("porter") || pos == "por" || pos == "pt" || pos.StartsWith ("guardameta");
		}

		/// <summary>
		/// Cambio en t: cada «sale» se empareja con un «entra» en un mismo SubstitutionEvent (In y Out, como el Programa A).
		/// Con portero-jugador el motivo es «cambio de posición» (PositionChange): marca el inicio del tiempo de PJ.
		/// </summary>
		public static List<SubstitutionEvent> Substitute (Project p, bool visitor, IList<Player> outs, IList<Player> ins, int t, bool flyingKeeper)
		{
			if (outs.Count != ins.Count || outs.Count == 0)
				throw new ArgumentException ("Un cambio necesita el mismo número de jugadores que salen y que entran.");
			var added = new List<SubstitutionEvent> ();
			for (int i = 0; i < outs.Count; i++) {
				var s = new SubstitutionEvent {
					EventType = p.SubstitutionsEventType, Team = Side (visitor), EventTime = new Time (t), Out = outs [i], In = ins [i],
					Reason = flyingKeeper ? SubstitutionReason.PositionChange : SubstitutionReason.PlayersSubstitution
				};
				p.Timeline.Add (s);
				added.Add (s);
			}
			return added;
		}

		/// <summary>¿Hay que preguntar si es portero-jugador? Sale algún portero y, tras el cambio, no queda ninguno en pista.</summary>
		public static bool AsksFlyingKeeper (Project p, bool visitor, IList<Player> outs, IList<Player> ins, int t)
		{
			if (!outs.Any (IsGoalkeeper))
				return false;
			var after = OnCourt (p, visitor, t).Where (x => !outs.Any (o => o.ID == x.ID)).Concat (ins);
			return !after.Any (IsGoalkeeper);
		}

		/// <summary>
		/// ¿Juega con portero-jugador en t? Empieza con un cambio marcado como portero-jugador y termina cuando vuelve
		/// a haber un portero en pista.
		/// </summary>
		public static bool FlyingKeeperAt (Project p, bool visitor, int t)
		{
			bool on = false;
			var court = new List<Player> ();
			foreach (var g in Changes (p, visitor).Where (s => s.EventTime.MSeconds <= t).GroupBy (s => s.EventTime.MSeconds)) {
				foreach (var s in g) {
					if (s.Out != null)
						court.RemoveAll (x => x.ID == s.Out.ID);
					if (s.In != null && !court.Any (x => x.ID == s.In.ID))
						court.Add (s.In);
				}
				if (g.Any (s => s.Reason == SubstitutionReason.PositionChange))
					on = true;
				if (court.Any (IsGoalkeeper))
					on = false;
			}
			return on;
		}

		/// <summary>Tiempo de partido con portero-jugador y goles a favor y en contra en ese tiempo, sumando los proyectos.</summary>
		public static OnCourtRow FlyingKeeper (IEnumerable<(Project P, int EndMs)> projects, bool visitor)
		{
			var r = new OnCourtRow { Label = "Portero-jugador" };
			foreach (var (p, end) in projects)
				foreach (var st in Stints (p, visitor, end).Where (s => FlyingKeeperAt (p, visitor, s.From))) {
					r.Ms += st.Ms;
					r.For += st.For;
					r.Against += st.Against;
				}
			return r;
		}

		/// <summary>Duración del vídeo del proyecto (ms), para cerrar el último tramo.</summary>
		public static int End (Project p) => (int)(p.Description?.FileSet?.FirstOrDefault ()?.Duration?.MSeconds ?? int.MaxValue / 2);
	}
}
