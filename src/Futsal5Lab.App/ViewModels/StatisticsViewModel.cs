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
using System.Globalization;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Futsal5Lab.App.Export;
using Futsal5Lab.Core.Store;

namespace Futsal5Lab.App.ViewModels
{
	public class StatRow
	{
		public string Name { get; set; }
		public string Color { get; set; }
		public int Count { get; set; }
		public double TotalMs { get; set; }
		public string Total => Fmt (TotalMs);
		public string Average => Count == 0 ? "—" : Fmt (TotalMs / Count);
		public string Share { get; set; }
		/// <summary>Ancho de la barra (px), proporcional al número de eventos.</summary>
		public double Bar { get; set; }

		internal static string Fmt (double ms)
		{
			var t = TimeSpan.FromMilliseconds (ms);
			return t.TotalHours >= 1 ? string.Format ("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds) :
				string.Format ("{0}:{1:00}", t.Minutes, t.Seconds);
		}
	}

	public class PlayerStatRow
	{
		public string Label { get; set; }
		public int Events { get; set; }
		public int Shots { get; set; }
		public int OnTarget { get; set; }
		public int Goals { get; set; }
		public int Losses { get; set; }
		public int Recoveries { get; set; }
		public int FoulsCommitted { get; set; }
		public int FoulsReceived { get; set; }
		public int Saves { get; set; }
		/// <summary>Tarjetas amarillas («Amarilla»).</summary>
		public int Yellow { get; set; }
		/// <summary>Expulsiones: doble amarilla o roja directa.</summary>
		public int Red { get; set; }
	}

	public class PeriodStatRow
	{
		public string Name { get; set; }
		public int Events { get; set; }
		public string Goals { get; set; }
		public int Shots { get; set; }
		public int FoulsCommitted { get; set; }
		public int FoulsReceived { get; set; }
	}

	/// <summary>Estadísticas del proyecto abierto: por categoría del panel, eventos y tiempo.</summary>
	/// <summary>Un evento del registro por minuto (Excel, PDF): minuto de partido, tramo de 5 minutos, bloque y quién.</summary>
	public record EventLogRow (string Minute, string Span, string Period, string Group, string Category, string Color,
		string Players, string Zone, int StartMs, int StopMs, string Video)
	{
		/// <summary>Evento y partido de origen (para ir a la jugada desde la pantalla).</summary>
		public TimelineEvent Event { get; init; }
		public Project Project { get; init; }
		/// <summary>Minuto de partido o, sin él, el tiempo en el vídeo.</summary>
		public string When => Minute.Length > 0 ? Minute : "vídeo " + StatRow.Fmt (StartMs);
		public Avalonia.Media.IBrush Brush => Avalonia.Media.Brush.Parse (Color);
	}

	public partial class StatisticsViewModel : ObservableObject
	{
		const double BAR = 220;
		readonly Project project;
		readonly List<TagButtonViewModel> buttons;
		readonly Project partner;

		/// <param name="partner">Proyecto con la otra parte del mismo partido (un vídeo por parte), o null.</param>
		public StatisticsViewModel (Project project, List<TagButtonViewModel> buttons, Project partner = null)
		{
			this.project = project;
			this.buttons = buttons;
			this.partner = partner;
			wholeMatch = partner != null;
			Refresh ();
		}

		/// <summary>Hay otro proyecto con la otra parte del partido.</summary>
		public bool HasPartner => partner != null;

		/// <summary>Estadísticas del partido completo (este vídeo y el de la otra parte) o solo de este vídeo.</summary>
		[ObservableProperty] bool wholeMatch;

		partial void OnWholeMatchChanged (bool value) => Refresh ();

		/// <summary>Eventos incluidos, con el proyecto al que pertenecen (para su minuto de partido), en orden de partido.</summary>
		List<(Project P, TimelineEvent E)> Items ()
		{
			// Los cambios de jugadores (StatEvent) no son eventos de juego
			var list = project.Timeline.Where (e => !(e is StatEvent)).Select (e => (project, e)).ToList ();
			if (WholeMatch && partner != null)
				list.AddRange (partner.Timeline.Where (e => !(e is StatEvent)).Select (e => (partner, e)));
			return list.OrderBy (x => MatchTime.At (x.Item1, (x.e.EventTime ?? x.e.Start).MSeconds) is MatchTime.Moment m ? m.Period : 0)
				.ThenBy (x => MatchTime.At (x.Item1, (x.e.EventTime ?? x.e.Start).MSeconds)?.ElapsedMs ?? 0)
				.ThenBy (x => x.e.Start.MSeconds).ToList ();
		}

		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (Shown))]
		List<StatRow> rows;

		/// <summary>Mostrar también las categorías sin eventos.</summary>
		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (Shown))]
		bool showAll;

		public List<StatRow> Shown => ShowAll ? Rows : Rows?.Where (r => r.Count > 0).ToList ();
		[ObservableProperty] string summary;
		[ObservableProperty] List<PlayerStatRow> playerRows;
		[ObservableProperty] List<PeriodStatRow> periodRows;
		public bool HasPlayers => PlayerRows?.Count > 0;
		public bool HasPeriods => PeriodRows?.Count > 0;
		partial void OnPlayerRowsChanged (List<PlayerStatRow> value) => OnPropertyChanged (nameof (HasPlayers));
		partial void OnPeriodRowsChanged (List<PeriodStatRow> value) => OnPropertyChanged (nameof (HasPeriods));

		// Un gol es un tiro a puerta (criterio habitual): cuenta en tiros, a puerta y puntería
		internal static readonly string[] shotNames = { "Tiro", "Tiro a puerta", "Tiro bloqueado", "Gol a favor" };
		internal static readonly string[] onTargetNames = { "Tiro a puerta", "Gol a favor" };
		internal static readonly string[] rivalShotNames = { "Tiro rival", "Tiro a puerta rival", "Gol en contra" };
		internal static readonly string[] rivalOnTargetNames = { "Tiro a puerta rival", "Gol en contra" };

		static int C (IEnumerable<TimelineEvent> evs, params string[] names) => evs.Count (e => names.Contains (e.EventType.Name));

		// ---- Minutos en pista, +/− y quintetos (cambios marcados en «En pista») ----
		/// <summary>0 = local, 1 = visitante (desplegable: dos botones de opción enlazados entraban en bucle al cambiar de proyecto).</summary>
		[ObservableProperty] int lineupTeam;
		bool LineupVisitor => LineupTeam == 1;
		[ObservableProperty] List<OnCourtRow> courtRows = new List<OnCourtRow> ();
		[ObservableProperty] List<OnCourtRow> fiveRows = new List<OnCourtRow> ();
		[ObservableProperty] bool hasLineups;

		partial void OnLineupTeamChanged (int value) => UpdateLineups ();

		List<(Project, int)> LineupProjects ()
		{
			var list = new List<(Project, int)> { (project, Lineups.End (project)) };
			if (WholeMatch && partner != null)
				list.Add ((partner, Lineups.End (partner)));
			return list;
		}

		void UpdateLineups ()
		{
			var ps = LineupProjects ();
			HasLineups = ps.Any (x => x.Item1.Timeline.OfType<SubstitutionEvent> ().Any ());
			CourtRows = Lineups.Players (ps, LineupVisitor);
			FiveRows = Lineups.Fives (ps, LineupVisitor).Take (10).ToList ();
			var pj = Lineups.FlyingKeeper (ps, LineupVisitor);
			FlyingKeeperText = pj.Ms <= 0 ? null : "Portero-jugador: " + pj.Minutes + " jugados · goles a favor " + pj.For + ", en contra " + pj.Against + " (" + pj.PlusMinus + ")";
			// Con uno menos o uno más por expulsión (siempre desde el punto de vista del equipo local)
			var lines = new List<string> ();
			foreach (bool rival in new [] { false, true }) {
				var x = Lineups.ShortHanded (ps, rival);
				if (x.Ms > 0)
					lines.Add ((rival ? "Con uno más (expulsión rival): " : "Con uno menos (expulsión): ") + x.Minutes + " · goles a favor " + x.For + ", en contra " + x.Against);
			}
			ShortHandedText = lines.Count == 0 ? null : string.Join ("\n", lines);
		}

		/// <summary>Tiempo con uno menos o uno más por expulsiones y goles en ese tiempo (null si no hubo).</summary>
		[ObservableProperty] string shortHandedText;

		/// <summary>Tiempo con portero-jugador del equipo elegido y goles en ese tiempo (null si no lo hubo).</summary>
		[ObservableProperty] string flyingKeeperText;

		// ---- Mapa de calor: eventos con zona del campo, filtrables por categoría y jugador ----
		public const string ALL_CATEGORIES = "Todas las categorías", ALL_PLAYERS = "Todos los jugadores";
		[ObservableProperty] List<string> heatCategories = new List<string> { ALL_CATEGORIES };
		[ObservableProperty] List<string> heatPlayers = new List<string> { ALL_PLAYERS };
		[ObservableProperty] string heatCategory = ALL_CATEGORIES;
		[ObservableProperty] string heatPlayer = ALL_PLAYERS;
		[ObservableProperty] List<PitchPoint> heatPoints = new List<PitchPoint> ();
		[ObservableProperty] string heatText;
		[ObservableProperty] bool hasZones;
		/// <summary>Leyenda del mapa: categoría, color y número de eventos.</summary>
		[ObservableProperty] List<LegendItem> heatLegend = new List<LegendItem> ();
		/// <summary>Puntos o manchas de calor.</summary>
		[ObservableProperty] bool heatMode = true;

		partial void OnHeatCategoryChanged (string value) => UpdateHeat ();
		partial void OnHeatPlayerChanged (string value) => UpdateHeat ();

		static string PlayerLabel (Player pl) => (pl.Number + " · " + pl.Name + " " + pl.LastName).Trim ();

		List<TimelineEvent> zoned = new List<TimelineEvent> ();

		void UpdateHeat ()
		{
			var colors = buttons.GroupBy (b => b.Name).ToDictionary (g => g.Key, g => g.First ().Color);
			var sel = zoned.Where (e => (HeatCategory == null || HeatCategory == ALL_CATEGORIES || e.EventType.Name == HeatCategory) &&
				(HeatPlayer == null || HeatPlayer == ALL_PLAYERS || (e.Players ?? new List<Player> ()).Any (pl => PlayerLabel (pl) == HeatPlayer))).ToList ();
			HeatLegend = sel.GroupBy (e => e.EventType.Name).OrderByDescending (g => g.Count ()).Select (g => new LegendItem {
				Name = g.Key, Count = g.Count (), Color = colors.TryGetValue (g.Key, out var c) ? c : "#E8A33D" }).ToList ();
			HeatPoints = sel.Select (e => {
				var pt = ZoneViewModel.Of (e);
				return new PitchPoint { X = pt.X, Y = pt.Y, Color = colors.TryGetValue (e.EventType.Name, out var c) ? c : null };
			}).ToList ();
			int Third (int k) => sel.Count (e => (int)Math.Min (2, ZoneViewModel.Of (e).X * 3) == k);
			HeatText = sel.Count == 0 ? "Ningún evento con zona para este filtro." :
				string.Format ("{0} eventos · campo propio {1} · zona media {2} · campo rival {3}", sel.Count, Third (0), Third (1), Third (2));
		}

		/// <summary>Resumen de juego (si el panel tiene esas categorías): tiros, goles, pérdidas…</summary>
		[ObservableProperty] string game;

		public void Refresh ()
		{
			RefreshAll ();
			RefreshLog ();
		}

		void RefreshAll ()
		{
			var items = Items ();
			var all = items.Select (x => x.E).ToList ();
			var list = buttons.GroupBy (b => b.Name).Select (g => {
				var evs = all.Where (e => e.EventType?.Name == g.Key).ToList ();
				return new StatRow { Name = g.First ().Name, Color = g.First ().Color, Count = evs.Count,
					TotalMs = evs.Sum (e => Math.Max (0, e.Stop.MSeconds - e.Start.MSeconds)) };
			}).ToList ();
			int total = list.Sum (r => r.Count);
			int max = Math.Max (1, list.Max (r => (int?)r.Count) ?? 1);
			foreach (var r in list) {
				r.Share = total == 0 ? "—" : (100.0 * r.Count / total).ToString ("0.#", CultureInfo.GetCultureInfo ("es-ES")) + " %";
				r.Bar = BAR * r.Count / max;
			}
			int N (string name) => list.Where (r => r.Name == name).Sum (r => r.Count);
			var parts = new List<string> ();
			if (list.Any (r => r.Name == "Tiro" || r.Name == "Tiro a puerta")) {
				int onTarget = onTargetNames.Sum (N), shots = shotNames.Sum (N);
				parts.Add (string.Format ("Tiros: {0} ({1} a puerta{2})", shots, onTarget,
					shots == 0 ? "" : ", " + (100 * onTarget / shots) + " %"));
			}
			// Un gol en contra también es un tiro del rival (como en la tabla de tiros)
			if (list.Any (r => (rivalShotNames.Contains (r.Name) || r.Name == "Parada") && r.Count > 0))
				parts.Add (string.Format ("Tiros rival: {0} · Paradas: {1}", rivalShotNames.Sum (N), N ("Parada")));
			if (list.Any (r => r.Name == "Gol a favor"))
				parts.Add (string.Format ("Goles: {0}–{1}", N ("Gol a favor"), N ("Gol en contra")));
			if (list.Any (r => r.Name == "Pérdida"))
				parts.Add (string.Format ("Pérdidas: {0} · Recuperaciones: {1}", N ("Pérdida"), N ("Recuperación")));
			if (list.Any (r => r.Name == "Falta cometida"))
				parts.Add (string.Format ("Faltas: {0} cometidas · {1} recibidas", N ("Falta cometida"), N ("Falta recibida")));
			Game = parts.Count == 0 ? null : string.Join ("   ·   ", parts);
			// Jugadores: por dorsal y nombre (cada proyecto tiene su copia de la plantilla)
			string Key (Player pl) => pl.Number + "|" + pl.Name + "|" + pl.LastName;
			var players = all.Where (e => e.Players != null).SelectMany (e => e.Players).GroupBy (Key).Select (g => g.First ());
			PlayerRows = players.Select (pl => {
				var evs = all.Where (e => e.Players != null && e.Players.Any (x => Key (x) == Key (pl))).ToList ();
				return new PlayerStatRow {
					Label = (pl.Number + " · " + pl.Name + " " + pl.LastName).Trim (), Events = evs.Count,
					Shots = C (evs, shotNames), OnTarget = C (evs, onTargetNames), Goals = C (evs, "Gol a favor"),
					Losses = C (evs, "Pérdida"), Recoveries = C (evs, "Recuperación"), FoulsCommitted = C (evs, "Falta cometida"),
					FoulsReceived = C (evs, "Falta recibida"), Saves = C (evs, "Parada"),
					Yellow = C (evs, Lineups.YELLOW), Red = C (evs, Lineups.SECOND_YELLOW, Lineups.RED)
				};
			}).OrderByDescending (r => r.Events).ToList ();
			// Partes: marcadas a mano o detectadas en el marcador (MatchTime)
			PeriodRows = items.Select (x => (x.E, M: MatchTime.At (x.P, (x.E.EventTime ?? x.E.Start).MSeconds))).Where (x => x.M != null)
				.GroupBy (x => x.M.Period).OrderBy (g => g.Key).Select (g => {
				var evs = g.Select (x => x.E).ToList ();
				return new PeriodStatRow {
					Name = g.Key + "ª parte", Events = evs.Count, Shots = C (evs, shotNames),
					Goals = C (evs, "Gol a favor") + "–" + C (evs, "Gol en contra"),
					FoulsCommitted = C (evs, "Falta cometida"), FoulsReceived = C (evs, "Falta recibida")
				};
			}).ToList ();
			Rows = list.OrderByDescending (r => r.Count).ThenBy (r => r.Name).ToList ();
			zoned = all.Where (e => ZoneViewModel.Of (e) != null).ToList ();
			HasZones = zoned.Count > 0;
			HeatCategories = new [] { ALL_CATEGORIES }.Concat (zoned.Select (e => e.EventType.Name).Distinct ().OrderBy (n => n)).ToList ();
			HeatPlayers = new [] { ALL_PLAYERS }.Concat (zoned.Where (e => e.Players != null).SelectMany (e => e.Players).Select (PlayerLabel).Distinct ().OrderBy (n => n)).ToList ();
			if (!HeatCategories.Contains (HeatCategory))
				HeatCategory = ALL_CATEGORIES;
			if (!HeatPlayers.Contains (HeatPlayer))
				HeatPlayer = ALL_PLAYERS;
			UpdateHeat ();
			UpdateLineups ();
			Summary = total == 0 ? "Aún no hay eventos etiquetados en este proyecto." :
				string.Format ("{0} eventos · {1} etiquetados · {2} categorías usadas", total,
					StatRow.Fmt (list.Sum (r => r.TotalMs)), list.Count (r => r.Count > 0));
		}

		static string ColName (int col)
		{
			string s = "";
			for (; col > 0; col = (col - 1) / 26)
				s = (char)('A' + (col - 1) % 26) + s;
			return s;
		}

		/// <summary>Peso de partida de una categoría personalizada según su nombre (asistencia, robo, error o fallo).</summary>
		static double DefaultCustomWeight (string name)
		{
			string n = name.ToLowerInvariant ();
			if (n.Contains ("asistencia")) return 2;
			if (n.Contains ("robo")) return 1.5;
			if (n.Contains ("error") || n.Contains ("fallo")) return -1.5;
			return 0;
		}

		/// <summary>Conteos de un jugador (incluidas sus categorías personalizadas) para el Excel.</summary>
		sealed class PlayerLine
		{
			public string Label;
			public int Ms, Plus, Events, Shots, OnTarget, Goals, Losses, Recoveries, FoulsCommitted, FoulsReceived, Saves, Yellow, Red;
			public Dictionary<string, int> Custom = new Dictionary<string, int> ();
		}

		/// <summary>Conteos de un quinteto del equipo local dentro de sus tramos en pista.</summary>
		sealed class FiveCount
		{
			public int TirosFavor, TirosContra, Recuperaciones, Perdidas, FaltasRecibidas, FaltasCometidas;
		}

		/// <summary>Eventos del equipo local dentro de cada tramo de un quinteto (clave: dorsales en orden).</summary>
		static Dictionary<string, FiveCount> FiveCounts (List<(Project P, TimelineEvent E)> items, List<(Project P, int EndMs)> lineups)
		{
			var d = new Dictionary<string, FiveCount> ();
			foreach (var (p, end) in lineups) {
				var timed = items.Where (x => x.P == p).Select (x => (Name: x.E.EventType?.Name ?? "", T: (x.E.EventTime ?? x.E.Start).MSeconds)).ToList ();
				foreach (var st in Lineups.Stints (p, false, end).Where (s => s.Court.Count == Lineups.ON_COURT)) {
					string label = string.Join (" · ", st.Court.OrderBy (x => x.Number).Select (x => x.Number.ToString ()));
					if (!d.TryGetValue (label, out var f))
						d [label] = f = new FiveCount ();
					foreach (var ev in timed.Where (x => x.T > st.From && x.T <= st.To))
						switch (ev.Name) {
							case "Tiro": case "Tiro a puerta": case "Tiro bloqueado": case "Gol a favor": f.TirosFavor++; break;
							case "Tiro rival": case "Tiro a puerta rival": case "Gol en contra": f.TirosContra++; break;
							case "Recuperación": f.Recuperaciones++; break;
							case "Pérdida": f.Perdidas++; break;
							case "Falta recibida": f.FaltasRecibidas++; break;
							case "Falta cometida": f.FaltasCometidas++; break;
						}
				}
			}
			return d;
		}

		/// <summary>Un mapa del campo del informe: título, número de eventos con posición e imagen PNG.</summary>
		sealed record ReportMap (string Title, int Count, string Summary, byte[] Png);

		/// <summary>Fila «nuestro equipo frente al rival»; sin valores es un subtítulo (acciones personalizadas).</summary>
		sealed record TeamLine (string Concept, double? Ours, double? Theirs);

		/// <summary>Datos calculados una sola vez para los dos informes (Excel y PDF): así los dos muestran las mismas cifras.</summary>
		// --- Registro de eventos en pantalla: filtro por bloque y por evento; clic = ir a la jugada ---
		public const string ALL_BLOCKS = "Todos los bloques", ALL_EVENTS = "Todos los eventos";
		List<EventLogRow> log = new List<EventLogRow> ();
		[ObservableProperty] List<string> logBlocks = new List<string> ();
		[ObservableProperty] List<string> logCategories = new List<string> ();
		[ObservableProperty] string logBlock = ALL_BLOCKS;
		[ObservableProperty] string logCategory = ALL_EVENTS;
		[ObservableProperty] List<EventLogRow> logItems = new List<EventLogRow> ();
		public bool HasLog => log.Count > 0;
		public string LogText => LogItems.Count + (LogItems.Count == 1 ? " evento" : " eventos") + (LogItems.Count < log.Count ? " de " + log.Count : "");

		/// <summary>Se pide ir a una jugada (la ventana pasa a Análisis con el evento seleccionado).</summary>
		public event Action<Project, TimelineEvent> GoTo;

		partial void OnLogBlockChanged (string value) => FilterLog (keepCategory: false);
		partial void OnLogCategoryChanged (string value) => FilterLog (keepCategory: true);
		partial void OnLogItemsChanged (List<EventLogRow> value) => OnPropertyChanged (nameof (LogText));

		void RefreshLog ()
		{
			log = EventLog ();
			string block = LogBlock, cat = LogCategory;
			var order = Futsal5Lab.App.Templates.FutsalTemplate.Groups.Select (g => g.Title).ToList ();
			LogBlocks = new [] { ALL_BLOCKS }.Concat (log.Select (x => x.Group).Distinct ()
				.OrderBy (g => order.IndexOf (g) < 0 ? int.MaxValue : order.IndexOf (g)).ThenBy (g => g)).ToList ();
			logBlock = LogBlocks.Contains (block) ? block : ALL_BLOCKS;
			OnPropertyChanged (nameof (LogBlock));
			FilterLog (keepCategory: false);
			if (LogCategories.Contains (cat) && cat != LogCategory)
				LogCategory = cat;
			OnPropertyChanged (nameof (HasLog));
		}

		void FilterLog (bool keepCategory)
		{
			var inBlock = log.Where (x => LogBlock == null || LogBlock == ALL_BLOCKS || x.Group == LogBlock).ToList ();
			if (!keepCategory) {
				LogCategories = new [] { ALL_EVENTS }.Concat (inBlock.Select (x => x.Category).Distinct ().OrderBy (c => c)).ToList ();
				logCategory = ALL_EVENTS;
				OnPropertyChanged (nameof (LogCategory));
			}
			LogItems = inBlock.Where (x => LogCategory == null || LogCategory == ALL_EVENTS || x.Category == LogCategory).ToList ();
		}

		/// <summary>Se pide añadir una jugada a la lista abierta en Análisis.</summary>
		public event Action<Project, TimelineEvent> AddToList;

		[CommunityToolkit.Mvvm.Input.RelayCommand]
		void AddEventToList (EventLogRow row)
		{
			if (row?.Event != null)
				AddToList?.Invoke (row.Project, row.Event);
		}

		[CommunityToolkit.Mvvm.Input.RelayCommand]
		void OpenEvent (EventLogRow row)
		{
			if (row?.Event != null)
				GoTo?.Invoke (row.Project, row.Event);
		}

		/// <summary>
		/// Registro de todos los eventos en orden de partido. Sin minuto de partido (crono sin lecturas o antes del saque)
		/// queda vacío y el evento se sitúa por su tiempo en el vídeo.
		/// </summary>
		public List<EventLogRow> EventLog ()
		{
			// Mismo color que la categoría en pantalla
			var colors = (Rows ?? new List<StatRow> ()).GroupBy (r => r.Name).ToDictionary (g => g.Key, g => g.First ().Color ?? "#888888");
			return Items ().Select (x => {
				var e = x.E;
				int t = (e.EventTime ?? e.Start).MSeconds;
				var mt = MatchTime.At (x.P, t);
				string minute = MatchTime.ClockPending (x.P) ? "" : MatchTime.Minute (x.P, e);
				string span = "Sin minuto";
				if (minute.Length > 0 && int.TryParse (minute.Split (':') [0], out int min))
					span = string.Format ("{0:00}-{1:00}'", min / 5 * 5, min / 5 * 5 + 5);
				string name = e.EventType?.Name ?? "";
				return new EventLogRow (minute, span, mt == null ? "" : mt.Period + "ª parte",
					Futsal5Lab.App.Templates.FutsalTemplate.GroupOf (name) ?? "Otras", name,
					colors.TryGetValue (name, out var c) ? c : "#888888",
					string.Join (", ", (e.Players ?? new List<Player> ()).Select (pl => (pl.Number + " " + pl.Name).Trim ())),
					ZoneViewModel.Of (e) is Futsal5Lab.Core.Common.Point z ? ZoneViewModel.Label (z.X, z.Y) : "",
					e.Start.MSeconds, e.Stop.MSeconds, System.IO.Path.GetFileName (x.P.Description?.FileSet?.FirstOrDefault ()?.FilePath ?? "")) {
					Event = e, Project = x.P };
			}).ToList ();
		}

		sealed class MatchReport
		{
			public ProjectDescription Desc;
			public List<(Project P, TimelineEvent E)> Items;
			public List<(Project, int)> Lineups;
			public string Local, Visitor, Subtitle;
			public List<(string Name, int Count)> CustomCount;
			public List<string> CustomNames;
			public List<(string Label, double W)> Weights;
			public List<(string Label, string Value, string Detail)> Cards;
			public List<TeamLine> TeamRows;
			public byte[] CompareChart, CategoriesChart, MinutesChart;
			public List<PlayerLine> Lines;
			public List<OnCourtRow> LocalMinutes, LocalFives;
			public Dictionary<string, FiveCount> Fives;
			public List<ReportMap> Maps;
			/// <summary>Tiempo con portero-jugador del equipo local y goles en ese tiempo.</summary>
			public OnCourtRow FlyingKeeper;
			/// <summary>Tiempo con uno menos (expulsión propia) y con uno más (expulsión rival), con los goles en ese tiempo.</summary>
			public OnCourtRow ShortHanded, PowerPlay;

			double CountOf (PlayerLine p, int i) => i switch {
				0 => p.Goals, 1 => p.Saves, 2 => p.Recoveries, 3 => p.OnTarget, 4 => p.FoulsReceived,
				5 => p.Shots - p.OnTarget, 6 => p.FoulsCommitted, 7 => p.Losses, 8 => p.Yellow, 9 => p.Red,
				_ => p.Custom.TryGetValue (CustomNames [i - 10], out var c) ? c : 0 };

			/// <summary>Valoración PIR con los pesos de partida (en el Excel se recalcula con fórmulas si se cambian).</summary>
			public double PirOf (PlayerLine p) => Enumerable.Range (0, Weights.Count).Sum (i => Weights [i].W * CountOf (p, i));

			/// <summary>Valoración proyectada a 20 minutos; solo con al menos 3 minutos jugados (como en el Excel).</summary>
			public double? Per20 (PlayerLine p) => p.Ms >= 180000 ? PirOf (p) * 1200000.0 / p.Ms : null;

			public FiveCount FiveOf (string label) => Fives.TryGetValue (label, out var f) ? f : new FiveCount ();

			/// <summary>Índice de dominio del quinteto: tiros, balones y faltas a favor menos en contra.</summary>
			public double Dom (FiveCount f) => (f.TirosFavor - f.TirosContra) + (f.Recuperaciones - f.Perdidas) + (f.FaltasRecibidas - f.FaltasCometidas);

			/// <summary>Rendimiento del quinteto por 20 minutos; solo con al menos 2 minutos juntos.</summary>
			public double? Rend (OnCourtRow x) => x.Ms / 1000.0 >= 120 ? ((x.For - x.Against) * 4 + Dom (FiveOf (x.Label))) * 1200.0 / (x.Ms / 1000.0) : null;
		}

		MatchReport Prepare ()
		{
			var r = new MatchReport { Desc = project.Description, Items = Items (), Lineups = LineupProjects () };
			var desc = r.Desc;
			var items = r.Items;
			int N (params string[] names) => names.Sum (n => Rows.FirstOrDefault (x => x.Name == n)?.Count ?? 0);
			string local = r.Local = desc.LocalName ?? "Local", visitor = r.Visitor = desc.VisitorName ?? "Visitante";
			long videoMs = desc.FileSet?.Sum (f => f.Duration?.MSeconds ?? 0) ?? 0;
			var subtitle = new[] { desc.Competition, desc.MatchDate.ToLocalTime ().ToString ("dd/MM/yyyy") /* se guarda en UTC */, "Tiempo analizado " + TimeSpan.FromMilliseconds (videoMs).ToString (@"h\:mm\:ss") };
			r.Subtitle = string.Join ("   ·   ", subtitle.Where (x => !string.IsNullOrWhiteSpace (x)));

			// Categorías que no son de la plantilla por defecto y tienen al menos un evento: personalizadas
			var standard = new HashSet<string> (Futsal5Lab.App.Templates.FutsalTemplate.Catalog ().Select (b => b.EventType.Name));
			r.CustomCount = items.Where (x => x.E.EventType != null && !standard.Contains (x.E.EventType.Name))
				.GroupBy (x => x.E.EventType.Name).Select (g => (Name: g.Key, Count: g.Count ()))
				.OrderByDescending (x => x.Count).ThenBy (x => x.Name).ToList ();
			var customNames = r.CustomNames = r.CustomCount.Select (x => x.Name).ToList ();

			// Pesos de la valoración PIR (editables en la hoja Jugadores del Excel)
			r.Weights = new List<(string Label, double W)> {
				("Gol a favor", 4), ("Parada", 2), ("Recuperación", 1.5), ("Tiro a puerta", 1), ("Falta recibida", 0.5),
				("Tiro fuera/bloq.", -0.5), ("Falta cometida", -1), ("Pérdida", -2),
				("Amarilla", -1), ("Roja o doble amarilla", -3),
			};
			r.Weights.AddRange (customNames.Select (n => (Label: n, W: DefaultCustomWeight (n))));

			// KPI y comparativa con el rival
			int goalsFor = N ("Gol a favor"), goalsAgainst = N ("Gol en contra");
			int shots = N (shotNames), onTarget = N (onTargetNames);
			int losses = N ("Pérdida"), recoveries = N ("Recuperación");
			int fouls = N ("Falta cometida"), foulsReceived = N ("Falta recibida");
			int rivalShots = N (rivalShotNames), rivalOnTarget = N (rivalOnTargetNames);
			int pct = shots == 0 ? 0 : (int)Math.Round (100.0 * onTarget / shots);
			r.Cards = new List<(string, string, string)> {
				("GOLES · LOCAL – VISITANTE", goalsFor + " – " + goalsAgainst, local + " – " + visitor),
				("TIROS · A PUERTA", shots + " · " + onTarget, onTarget + " a puerta (" + pct + " %)"),
				("PÉRDIDAS", losses.ToString (), "Recuperaciones: " + recoveries),
				("RECUPERACIONES", recoveries.ToString (), "Balance: " + (recoveries - losses).ToString ("+0;-0;0")),
				("FALTAS COMETIDAS · RECIBIDAS", fouls + " · " + foulsReceived, "Recibidas: " + foulsReceived),
			};
			r.TeamRows = new List<TeamLine> {
				new ("Goles", goalsFor, goalsAgainst),
				new ("Tiros", shots, rivalShots),
				new ("Tiros a puerta", onTarget, rivalOnTarget),
				new ("Paradas", N ("Parada", "Parada de tiro a puerta"), null),
				new ("Pérdidas", losses, null),
				new ("Recuperaciones", recoveries, null),
				new ("Faltas (cometidas por cada equipo)", fouls, foulsReceived),
			};
			if (customNames.Count > 0) {
				r.TeamRows.Add (new ("Acciones personalizadas / tácticas", null, null));
				r.TeamRows.AddRange (r.CustomCount.Select (c => new TeamLine (c.Name, c.Count, null)));
			}
			r.CompareChart = Futsal5Lab.App.Export.ChartRenderer.Compare ("Nuestro equipo frente al rival",
				new[] { "Tiros", "Tiros a puerta", "Pérdidas", "Recuperaciones", "Faltas" },
				new double?[] { shots, onTarget, losses, recoveries, fouls },
				new double?[] { rivalShots, rivalOnTarget, null, null, foulsReceived }, local, visitor);
			var bars = Rows.Where (x => x.Count > 0).OrderByDescending (x => x.Count)
				.Select (x => new Futsal5Lab.App.Export.ChartBar (x.Name, x.Count, x.Color)).ToList ();
			r.CategoriesChart = bars.Count > 0 ? Futsal5Lab.App.Export.ChartRenderer.Bars ("Distribución de acciones del partido", bars) : null;

			// Jugadores: plantilla que ha estado en pista (aunque no tenga eventos), con minutos y valoración PIR
			var localMinutes = r.LocalMinutes = Lineups.Players (r.Lineups, false);
			var minutesOf = localMinutes.ToDictionary (x => x.Label, x => x.Ms);
			var plusOf = localMinutes.ToDictionary (x => x.Label, x => x.For - x.Against);
			var customByPlayer = new Dictionary<string, Dictionary<string, int>> ();
			foreach (var x in items.Where (x => x.E.EventType != null && customNames.Contains (x.E.EventType.Name)))
				foreach (var pl in x.E.Players ?? new List<Player> ()) {
					string l = PlayerLabel (pl);
					if (!customByPlayer.TryGetValue (l, out var dict))
						customByPlayer [l] = dict = new Dictionary<string, int> ();
					dict [x.E.EventType.Name] = dict.GetValueOrDefault (x.E.EventType.Name) + 1;
				}
			Dictionary<string, int> CustomOf (string label) => customByPlayer.TryGetValue (label, out var c) ? c : new Dictionary<string, int> ();
			var lines = PlayerRows.Select (x => new PlayerLine {
				Label = x.Label, Ms = minutesOf.GetValueOrDefault (x.Label), Plus = plusOf.GetValueOrDefault (x.Label), Events = x.Events,
				Shots = x.Shots, OnTarget = x.OnTarget, Goals = x.Goals, Losses = x.Losses, Recoveries = x.Recoveries,
				FoulsCommitted = x.FoulsCommitted, FoulsReceived = x.FoulsReceived, Saves = x.Saves, Yellow = x.Yellow, Red = x.Red,
				Custom = CustomOf (x.Label) }).ToList ();
			var withEvents = new HashSet<string> (PlayerRows.Select (x => x.Label));
			foreach (var m in localMinutes.Where (m => !withEvents.Contains (m.Label)))
				lines.Add (new PlayerLine { Label = m.Label, Ms = m.Ms, Plus = m.For - m.Against, Custom = CustomOf (m.Label) });
			r.Lines = lines.OrderByDescending (r.PirOf).ThenByDescending (p => p.Ms).ToList ();
			var squadBars = localMinutes.Select (x => new Futsal5Lab.App.Export.ChartBar (x.Label, x.Ms / 60000.0, "#1E293B", x.Minutes)).ToList ();
			r.MinutesChart = squadBars.Count > 0 ? Futsal5Lab.App.Export.ChartRenderer.Bars ("Minutos jugados · " + local, squadBars) : null;

			// Quintetos del equipo local, ordenados por rendimiento
			r.FlyingKeeper = Lineups.FlyingKeeper (r.Lineups, false);
			r.ShortHanded = Lineups.ShortHanded (r.Lineups, false);
			r.PowerPlay = Lineups.ShortHanded (r.Lineups, true);
			r.Fives = FiveCounts (items, r.Lineups);
			r.LocalFives = Lineups.Fives (r.Lineups, false).OrderByDescending (x => r.Rend (x) ?? double.MinValue).ThenByDescending (x => x.Ms).ToList ();

			// Mapas del campo: tres pistas con el mismo dibujo que la pantalla (manchas y puntos por categoría)
			var colors = buttons.GroupBy (b => b.Name).ToDictionary (g => g.Key, g => g.First ().Color);
			string ColorOf (TimelineEvent e) => colors.TryGetValue (e.EventType?.Name ?? "", out var c) ? c : "#E8A33D";
			var located = items.Select (x => (x.E, Pt: ZoneViewModel.Of (x.E))).Where (x => x.Pt != null).ToList ();
			var maps = new (string Title, Func<TimelineEvent, bool> Pick)[] {
				("Actividad general del equipo", e => true),
				("Tiros y finalización", e => shotNames.Contains (e.EventType?.Name) || e.EventType?.Name == "Gol a favor"),
				("Pérdidas y recuperaciones", e => e.EventType?.Name == "Pérdida" || e.EventType?.Name == "Recuperación"),
			};
			r.Maps = new List<ReportMap> ();
			foreach (var (title, pick) in maps) {
				var sel = located.Where (x => pick (x.E)).ToList ();
				var dots = sel.Select (x => new Futsal5Lab.App.Export.MapDot (x.Pt.X, x.Pt.Y, ColorOf (x.E))).ToList ();
				var legend = sel.GroupBy (x => x.E.EventType?.Name ?? "Sin tipo").OrderByDescending (g => g.Count ())
					.Select (g => new Futsal5Lab.App.Export.MapLegend (g.Key, ColorOf (g.First ().E), g.Count ())).ToList ();
				int Third (int k) => sel.Count (x => (int)Math.Min (2, x.Pt.X * 3) == k);
				string summary = title + " · " + (sel.Count == 0 ? "ningún evento con posición." :
					string.Format ("{0} eventos · campo propio {1} · zona media {2} · campo rival {3}", sel.Count, Third (0), Third (1), Third (2)));
				r.Maps.Add (new ReportMap (title, sel.Count, summary,
					Futsal5Lab.App.Export.PitchMapRenderer.Render ("Mapa de estadísticas", dots, legend, summary)));
			}
			return r;
		}

		/// <summary>
		/// Informe PDF con la misma estructura y cifras que el Excel (sin la línea temporal, que en el Excel es una tabla larga):
		/// resumen con tarjetas, comparativa, lectura rápida, categorías y partes; jugadores; quintetos; minutos y mapas.
		/// </summary>
		public void SavePdf (System.IO.Stream output) =>
			Futsal5Lab.App.Export.PdfReport.Render (Futsal5Lab.App.Export.PdfReport.Build (PdfModel ()), output);

		/// <summary>Modelo del informe PDF a partir de los mismos datos que el Excel.</summary>
		public Futsal5Lab.App.Export.PdfMatchReport PdfModel ()
		{
			var rep = Prepare ();
			string Mmss (int ms) => string.Format ("{0}:{1:00}", ms / 60000, ms / 1000 % 60);
			string One (double v) => v.ToString ("0.0", CultureInfo.GetCultureInfo ("es-ES"));
			var m = new Futsal5Lab.App.Export.PdfMatchReport {
				Title = rep.Local + " – " + rep.Visitor, Subtitle = rep.Subtitle,
				Cards = rep.Cards, CompareChart = rep.CompareChart, CategoriesChart = rep.CategoriesChart, MinutesChart = rep.MinutesChart,
			};
			m.Team.AddRange (rep.TeamRows.Select (t => (t.Concept, t.Ours, t.Theirs)));
			m.Categories.AddRange (Rows.Where (x => x.Count > 0).OrderByDescending (x => x.Count).ThenBy (x => x.Name)
				.Select (x => new Futsal5Lab.App.Export.PdfCategory (x.Name, x.Color, x.Count, x.Share, x.Total, x.Average)));
			m.Periods.AddRange ((PeriodRows ?? new List<PeriodStatRow> ())
				.Select (x => new Futsal5Lab.App.Export.PdfPeriod (x.Name, x.Events, x.Goals, x.Shots, x.FoulsCommitted, x.FoulsReceived)));
			m.Players.AddRange (rep.Lines.Select (p => new Futsal5Lab.App.Export.PdfPlayer (p.Label, Mmss (p.Ms), p.Events, p.Shots, p.OnTarget,
				p.Goals, p.Losses, p.Recoveries, p.FoulsCommitted, p.FoulsReceived, p.Saves, p.Plus, rep.PirOf (p), rep.Per20 (p), p.Yellow, p.Red)));
			m.Fives.AddRange (rep.LocalFives.Select (f => new Futsal5Lab.App.Export.PdfFive (f.Label, f.Minutes, f.For, f.Against,
				rep.Dom (rep.FiveOf (f.Label)), rep.Rend (f))));
			m.Maps.AddRange (rep.Maps.Select (x => (x.Title + " (" + x.Count + " eventos)", x.Png)));
			m.Events.AddRange (EventLog ().Select (x => new Futsal5Lab.App.Export.PdfEvent (x.Minute, x.Period, x.Group, x.Category, x.Color, x.Players, x.Zone,
				string.Format ("{0}:{1:00}", x.StartMs / 60000, x.StartMs / 1000 % 60))));

			// Lectura rápida: lo mismo que calculan las fórmulas del Excel con los pesos de partida
			if (m.Players.Count > 0) {
				var mvp = m.Players.OrderByDescending (p => p.Pir).First ();
				m.QuickRead.Add (("MVP (mayor valoración PIR)", mvp.Label, One (mvp.Pir)));
				var best = m.Players.Where (p => p.Per20 != null).OrderByDescending (p => p.Per20).FirstOrDefault ();
				m.QuickRead.Add (("Más rentable por minuto (Val. / 20 min)", best?.Label ?? "—", best?.Per20 is double v ? One (v) : "—"));
				var worst = m.Players.OrderBy (p => p.Balance).First ();
				m.QuickRead.Add (("Jugador a revisar (peor balance balón)", worst.Label, worst.Balance.ToString ("+0;-0;0")));
			}
			foreach (var (row, label) in new [] { (rep.FlyingKeeper, "Portero-jugador (tiempo y goles)"), (rep.ShortHanded, "Con uno menos por expulsión (tiempo y goles)"),
					(rep.PowerPlay, "Con uno más por expulsión rival (tiempo y goles)") })
				if (row.Ms > 0)
					m.QuickRead.Add ((label, row.Minutes + " jugados", row.For + " – " + row.Against));
			var five = m.Fives.Where (f => f.Rend != null).OrderByDescending (f => f.Rend).FirstOrDefault ();
			if (five != null)
				m.QuickRead.Add (("Mejor quinteto (rendimiento / 20 min)", five.Label, One (five.Rend.Value)));
			return m;
		}

		/// <summary>
		/// Libro Excel de informe: Resumen y Equipo (banner, KPI, comparativa, lectura rápida y guía), Jugadores (valoración PIR
		/// con pesos editables), Quintetos (dominio y rendimiento), Minutos, Línea Temporal y Mapas de Calor.
		/// Minutos y quintetos siempre usan el minuto de partido (crono si hay, tiempo corrido si no).
		/// </summary>
		public void SaveExcel (System.IO.Stream output)
		{
			using var wb = new ClosedXML.Excel.XLWorkbook ();
			var rep = Prepare ();
			var desc = rep.Desc;
			var items = rep.Items;
			var lineups = rep.Lineups;
			var streams = new List<System.IO.MemoryStream> ();
			string local = rep.Local, visitor = rep.Visitor;
			var customCount = rep.CustomCount;
			var customNames = rep.CustomNames;
			int K = customNames.Count;
			var weights = rep.Weights;

			// Inserta un gráfico PNG a su tamaño natural y devuelve las filas que ocupa (para apilar gráficos sin solaparse)
			int Place (ClosedXML.Excel.IXLWorksheet ws, byte[] png, int row, int col, string name)
			{
				var stream = new System.IO.MemoryStream (png);
				streams.Add (stream);
				ws.AddPicture (stream, name).MoveTo (ws.Cell (row, col));
				using var bmp = SkiaSharp.SKBitmap.Decode (png);
				return (int)Math.Ceiling (bmp.Height / 20.0) + 2;
			}

			// 1. Resumen y Equipo: banner del partido, tarjetas KPI, comparativa, lectura rápida y guía
			var rs = wb.Worksheets.Add ("Resumen y Equipo");
			ExcelStyle.Banner (rs, 1, 10, local + " – " + visitor, 18);
			ExcelStyle.Banner (rs, 2, 10, rep.Subtitle, 11, bold: false);

			ExcelStyle.Cards (rs, 4, rep.Cards);

			// Nuestro equipo frente al rival. Las pérdidas y recuperaciones del rival no se registran: celda vacía.
			int teamRow = 8;
			var teamRange = ExcelStyle.Table (rs, teamRow, new[] { "Concepto", "Nuestro equipo", "Rival" },
				rep.TeamRows.Select (r => new object[] { r.Concept, r.Ours, r.Theirs }), filter: false);
			if (K > 0) {
				var sub = rs.Range (teamRow + 8, 1, teamRow + 8, 3);
				sub.Style.Font.Italic = true;
				sub.Style.Font.FontColor = ClosedXML.Excel.XLColor.FromHtml ("#64748B");
			}

			// Gráficos a la derecha de las tablas, apilados: comparativa y distribución de categorías
			int next = teamRow;
			next += Place (rs, rep.CompareChart, next, 8, "Comparativa");
			if (rep.CategoriesChart != null)
				next += Place (rs, rep.CategoriesChart, next, 8, "Categorías");

			// Lectura rápida: las fórmulas se escriben al final, cuando se conocen las filas de Jugadores y Quintetos
			int lecRow = teamRange.LastRow ().RowNumber () + 3;
			ExcelStyle.Table (rs, lecRow, new[] { "Lectura rápida del partido", "Jugador / quinteto", "Valor" }, new object[][] {
				new object[] { "MVP (mayor valoración PIR)", null, null },
				new object[] { "Más rentable por minuto (Val. / 20 min)", null, null },
				new object[] { "Jugador a revisar (peor balance balón)", null, null },
				new object[] { "Mejor quinteto (rendimiento / 20 min)", null, null },
			}, filter: false);

			int catRow = lecRow + 7;
			var catRange = ExcelStyle.Table (rs, catRow, new[] { "Categoría", "Eventos", "Porcentaje", "Tiempo total (s)", "Duración media (s)" },
				Rows.OrderByDescending (x => x.Count).ThenBy (x => x.Name).Select (x => new object[] { x.Name, x.Count, x.Count == 0 ? 0 : Math.Round (100.0 * x.Count / Math.Max (1, Rows.Sum (y => y.Count)), 1),
					Math.Round (x.TotalMs / 1000.0, 1), x.Count == 0 ? 0 : Math.Round (x.TotalMs / 1000.0 / x.Count, 1) }), filter: false);
			if (Rows.Count > 0)
				ExcelStyle.SumRow (rs, catRange.LastRow ().RowNumber () + 1, catRow + 1, catRange.LastRow ().RowNumber (), 5, new[] { 2, 4 });

			int partRow = catRange.LastRow ().RowNumber () + 4;
			var partRange = ExcelStyle.Table (rs, partRow, new[] { "Parte", "Eventos", "Goles", "Tiros", "Faltas cometidas", "Faltas recibidas" },
				PeriodRows.Select (x => new object[] { x.Name, x.Events, x.Goals, x.Shots, x.FoulsCommitted, x.FoulsReceived }), filter: false);
			if (PeriodRows.Count > 0)
				ExcelStyle.SumRow (rs, partRange.LastRow ().RowNumber () + 1, partRow + 1, partRange.LastRow ().RowNumber (), 6, new[] { 2, 3, 4, 5, 6 });

			int guideRow = partRange.LastRow ().RowNumber () + 3;
			ExcelStyle.Note (rs, guideRow, 1, 6, "Guía de lectura. Resumen y Equipo: marcador, KPI, comparativa y lectura rápida. Jugadores: estadísticas individuales, minutos y valoración PIR con pesos editables. Quintetos: minutos y rendimiento de cada cinco en pista. Minutos: minutos y +/− de cada jugador (ambos equipos). Línea Temporal: cada evento con su minuto e inicio y fin en el vídeo. Mapas de Calor: posición de los eventos sobre la pista.", 58);
			ExcelStyle.Note (rs, guideRow + 1, 1, 6, "Cómo se miden los tiempos: si el partido tiene crono, los minutos siguen el marcador leído en el vídeo; si el crono aún no está leído, no se cuenta minutaje. Sin crono, se usa el tiempo corrido del vídeo desde el saque.", 44);
			ExcelStyle.Fit (rs);

			// 2. Jugadores: plantilla que ha estado en pista (aunque no tenga eventos), con minutos y valoración PIR
			var js = wb.Worksheets.Add ("Jugadores");
			var localMinutes = rep.LocalMinutes;
			var lines = rep.Lines;

			// Tras las categorías personalizadas van las dos columnas de tarjetas
			int KC = K + 2;
			int cBal = 12 + KC, cPct = 13 + KC, cPlus = 14 + KC, cPir = 15 + KC, cV20 = 16 + KC, cWLab = 18 + KC, cWVal = 19 + KC;
			var heads = new List<string> { "Jugador", "Minutos", "Eventos", "Tiros", "A puerta", "Goles", "Pérdidas", "Recuperaciones", "Faltas cometidas", "Faltas recibidas", "Paradas" };
			heads.AddRange (customNames);
			heads.AddRange (new[] { "Amarillas", "Rojas" });
			heads.AddRange (new[] { "Balance balón", "Puntería", "+/− en pista", "Valoración (PIR)", "Val. / 20 min" });
			var jRows = lines.Select (p => {
				var row = new List<object> { p.Label, ExcelStyle.Days (p.Ms), p.Events, p.Shots, p.OnTarget, p.Goals, p.Losses, p.Recoveries, p.FoulsCommitted, p.FoulsReceived, p.Saves };
				row.AddRange (customNames.Select (n => (object)(p.Custom.TryGetValue (n, out var c) ? c : 0)));
				row.AddRange (new object[] { p.Yellow, p.Red, null, null, p.Plus, null, null });
				return row.ToArray ();
			}).ToList ();
			var jRange = ExcelStyle.Table (js, 1, heads.ToArray (), jRows, new Dictionary<int, string> { { 1, ExcelStyle.Clock }, { cPlus - 1, "+0;-0;0" } }, freeze: true);
			int jLast = lines.Count + 1;
			// Termino de la valoración: conteo × peso de su celda editable ($)
			string Term (int i, int r) => i switch {
				0 => ColName (6) + r, 1 => ColName (11) + r, 2 => ColName (8) + r, 3 => ColName (5) + r, 4 => ColName (10) + r,
				5 => "(" + ColName (4) + r + "-" + ColName (5) + r + ")", 6 => ColName (9) + r, 7 => ColName (7) + r,
				8 => ColName (12 + K) + r, 9 => ColName (13 + K) + r,
				_ => ColName (12 + i - 10) + r };
			for (int i = 0; i < lines.Count; i++) {
				int r = 2 + i;
				js.Cell (r, cBal).FormulaA1 = $"={ColName (8)}{r}-{ColName (7)}{r}";
				js.Cell (r, cBal).Style.NumberFormat.Format = "+0;-0;0";
				js.Cell (r, cPct).FormulaA1 = $"=IF({ColName (4)}{r}>0,{ColName (5)}{r}/{ColName (4)}{r},0)";
				js.Cell (r, cPct).Style.NumberFormat.Format = "0.0%";
				js.Cell (r, cPir).FormulaA1 = "=" + string.Join ("+", Enumerable.Range (0, weights.Count).Select (k => Term (k, r) + "*$" + ColName (cWVal) + "$" + (2 + k)));
				js.Cell (r, cPir).Style.NumberFormat.Format = "0.0";
				js.Cell (r, cV20).FormulaA1 = $"=IF({ColName (2)}{r}*86400>=180,{ColName (cPir)}{r}*1200/({ColName (2)}{r}*86400),\"\")";
				js.Cell (r, cV20).Style.NumberFormat.Format = "0.0";
			}
			// Tabla de pesos editable, a la derecha de la tabla de jugadores
			var weightRows = weights.Select (w => (object[])new object[] { w.Label, w.W }).ToList ();
			ExcelStyle.Table (js, 1, new[] { "Concepto (valoración PIR)", "Peso editable" }, weightRows, new Dictionary<int, string> { { 1, "0.0" } }, filter: false, col0: cWLab);
			for (int i = 0; i < weights.Count; i++)
				js.Cell (2 + i, cWVal).Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml ("#FEF9C3");
			ExcelStyle.Note (js, weights.Count + 3, cWLab, cWVal, "Celdas amarillas: pesos editables. Si cambias uno, la valoración de todos los jugadores se recalcula.", 44);
			if (lines.Count > 0) {
				int tot = jLast + 1;
				var sumCols = Enumerable.Range (2, 10).Concat (Enumerable.Range (12, KC)).Concat (new[] { cBal, cPlus, cPir }).ToArray ();
				ExcelStyle.SumRow (js, tot, 2, jLast, cV20, sumCols);
				js.Cell (tot, 2).Style.NumberFormat.Format = ExcelStyle.Clock;
				// Totales de equipo: puntería = a puerta / tiros; Val./20 min = PIR total por cada 20 min de jugador
				js.Cell (tot, cPct).FormulaA1 = $"=IF(SUM({ColName (4)}2:{ColName (4)}{jLast})>0,SUM({ColName (5)}2:{ColName (5)}{jLast})/SUM({ColName (4)}2:{ColName (4)}{jLast}),0)";
				js.Cell (tot, cPct).Style.NumberFormat.Format = "0.0%";
				js.Cell (tot, cV20).FormulaA1 = $"=IF(SUM({ColName (2)}2:{ColName (2)}{jLast})*86400>=180,SUM({ColName (cPir)}2:{ColName (cPir)}{jLast})*1200/(SUM({ColName (2)}2:{ColName (2)}{jLast})*86400),\"\")";
				js.Cell (tot, cV20).Style.NumberFormat.Format = "0.0";
				ExcelStyle.Balance (js.Range (2, cBal, jLast, cBal));
				ExcelStyle.Balance (js.Range (2, cPlus, jLast, cPlus));
				ExcelStyle.Balance (js.Range (2, cPir, jLast, cPir));
				int leg = tot + 2;
				string[] legend = {
					"Balance balón: recuperaciones menos pérdidas. Positivo = gana más balones de los que pierde.",
					"Puntería (%): tiros a puerta sobre el total de tiros. Un gol cuenta como tiro a puerta.",
					"Amarillas y Rojas: tarjetas del jugador. Rojas incluye la doble amarilla y la roja directa (expulsión).",
					"+/− en pista: goles del equipo a favor menos en contra mientras el jugador estaba sobre la pista.",
					"Valoración (PIR futsal): índice global de impacto, calculado con la tabla de pesos amarilla situada a la derecha.",
					"Val. / 20 min: valoración proyectada a 20 minutos, para comparar titulares y suplentes. Solo se calcula con al menos 3 minutos. En la fila Total: PIR total por cada 20 minutos de jugador.",
					"Categorías personalizadas: cada categoría creada en la plantilla aparece como columna y como fila de pesos (por defecto 0; asistencia = +2, robo = +1,5, error o fallo = −1,5).",
					"Orden: la lista sale ordenada por valoración con los pesos de partida. Si cambias un peso, los valores se recalculan al instante, pero Excel no reordena la lista sola: para reordenar, pulsa la flecha del autofiltro de «Valoración (PIR)» y elige «Ordenar de mayor a menor».",
				};
				for (int i = 0; i < legend.Length; i++)
					ExcelStyle.Note (js, leg + i, 1, cV20, legend [i], 30);
			}
			ExcelStyle.Fit (js);

			// 3. Quintetos del equipo local con dominio y rendimiento (fórmulas); el visitante, solo minutos y goles
			var qs = wb.Worksheets.Add ("Quintetos");
			FiveCount FiveOf (string label) => rep.FiveOf (label);
			var localFives = rep.LocalFives;
			var qRows = new List<object[]> ();
			foreach (var x in localFives) {
				var f = FiveOf (x.Label);
				qRows.Add (new object[] { "Local", x.Label, ExcelStyle.Days (x.Ms), x.Ms / 1000, x.For, x.Against, x.For - x.Against,
					f.TirosFavor, f.TirosContra, f.Recuperaciones, f.Perdidas, f.FaltasRecibidas, f.FaltasCometidas, null, null });
			}
			foreach (var x in Lineups.Fives (lineups, true))
				qRows.Add (new object[] { "Visitante", x.Label, ExcelStyle.Days (x.Ms), x.Ms / 1000, x.For, x.Against, x.For - x.Against,
					null, null, null, null, null, null, null, null });
			var qFormats = new Dictionary<int, string> { { 2, ExcelStyle.Clock }, { 6, "+0;-0;0" } };
			var qRange = ExcelStyle.Table (qs, 1, new[] { "Equipo", "Quinteto (dorsales)", "Minutos", "Segundos juntos", "Goles a favor", "Goles en contra", "+/−",
					"Tiros a favor", "Tiros en contra", "Recuperaciones", "Pérdidas", "Faltas recibidas", "Faltas cometidas", "Índice de dominio", "Rendimiento / 20 min" },
				qRows.Count > 0 ? qRows : new List<object[]> { new object[] { null, "Sin quinteto registrado en el partido" } }, qFormats, freeze: true);
			for (int i = 0; i < localFives.Count; i++) {
				int r = 2 + i;
				qs.Cell (r, 14).FormulaA1 = $"=({ColName (8)}{r}-{ColName (9)}{r})+({ColName (10)}{r}-{ColName (11)}{r})+({ColName (12)}{r}-{ColName (13)}{r})";
				qs.Cell (r, 15).FormulaA1 = $"=IF({ColName (4)}{r}>=120,(({ColName (5)}{r}-{ColName (6)}{r})*4+{ColName (14)}{r})*1200/{ColName (4)}{r},\"\")";
				qs.Cell (r, 15).Style.NumberFormat.Format = "0.0";
				qs.Cell (r, 14).Style.NumberFormat.Format = "+0;-0;0";
			}
			if (qRows.Count > 0) {
				ExcelStyle.Balance (qs.Range (2, 7, qRange.LastRow ().RowNumber (), 7));
				ExcelStyle.Balance (qs.Range (2, 14, qRange.LastRow ().RowNumber (), 15));
				int leg = qRange.LastRow ().RowNumber () + 2;
				ExcelStyle.Note (qs, leg, 1, 15, "Índice de dominio: diferencia de tiros a favor y en contra, más recuperaciones menos pérdidas, más faltas recibidas menos faltas cometidas. Mide si el quinteto somete al rival aunque no haya goles.", 30);
				ExcelStyle.Note (qs, leg + 1, 1, 15, "Rendimiento / 20 min: goles a favor menos en contra (× 4) más el índice de dominio, llevado a 20 minutos. Solo se muestra con al menos 2 minutos juntos. Los dominios y rendimientos son del equipo local; los quintetos del visitante muestran minutos y goles. Para reordenar tras cambiar pesos, usa la flecha del autofiltro de «Rendimiento / 20 min» y ordena de mayor a menor (Excel no reordena solo).", 30);
			}
			ExcelStyle.Fit (qs);

			// 4. Minutos: local y visitante en la misma hoja, con columna «Equipo»
			var ms = wb.Worksheets.Add ("Minutos");
			var mRows = new List<object[]> ();
			foreach (bool visitorTeam in new[] { false, true }) {
				string team = visitorTeam ? "Visitante" : "Local";
				foreach (var x in Lineups.Players (lineups, visitorTeam))
					mRows.Add (new object[] { team, x.Label, ExcelStyle.Days (x.Ms), x.Ms / 1000, x.For, x.Against, x.For - x.Against });
			}
			int extra = localMinutes.Count;
			foreach (var (sp, label) in new [] { (rep.FlyingKeeper, "Portero-jugador (tiempo total)"), (rep.ShortHanded, "Con uno menos por expulsión"),
					(rep.PowerPlay, "Con uno más por expulsión rival") })
				if (sp.Ms > 0)
					mRows.Insert (extra++, new object[] { "Local", label, ExcelStyle.Days (sp.Ms), sp.Ms / 1000, sp.For, sp.Against, sp.For - sp.Against });
			var mFormats = new Dictionary<int, string> { { 2, ExcelStyle.Clock } };
			var mRange = ExcelStyle.Table (ms, 1, new[] { "Equipo", "Jugador", "Minutos", "Segundos jugados", "Goles a favor en pista", "Goles en contra en pista", "+/−" },
				mRows.Count > 0 ? mRows : new List<object[]> { new object[] { null, "Sin quinteto registrado en el partido" } }, mFormats, freeze: true);
			if (mRows.Count > 0)
				ExcelStyle.Balance (ms.Range (2, 7, mRange.LastRow ().RowNumber (), 7));
			ExcelStyle.Fit (ms);
			// Gráfico de minutos de la plantilla local (las barras muestran mm:ss)
			if (rep.MinutesChart != null)
				Place (ms, rep.MinutesChart, 1, 9, "Minutos");

			// Lectura rápida: fórmulas INDEX/MATCH sobre Jugadores y Quintetos
			if (lines.Count > 0) {
				string Rng (string sheet, int col, int last) => sheet + "!$" + ColName (col) + "$2:$" + ColName (col) + "$" + last;
				string names = Rng ("Jugadores", 1, jLast);
				string pir = Rng ("Jugadores", cPir, jLast), v20 = Rng ("Jugadores", cV20, jLast), bal = Rng ("Jugadores", cBal, jLast);
				rs.Cell (lecRow + 1, 2).FormulaA1 = $"=IFERROR(INDEX({names},MATCH(MAX({pir}),{pir},0)),\"—\")";
				rs.Cell (lecRow + 1, 3).FormulaA1 = $"=IFERROR(MAX({pir}),\"—\")";
				rs.Cell (lecRow + 2, 2).FormulaA1 = $"=IFERROR(INDEX({names},MATCH(MAX({v20}),{v20},0)),\"—\")";
				rs.Cell (lecRow + 2, 3).FormulaA1 = $"=IFERROR(MAX({v20}),\"—\")";
				rs.Cell (lecRow + 3, 2).FormulaA1 = $"=IFERROR(INDEX({names},MATCH(MIN({bal}),{bal},0)),\"—\")";
				rs.Cell (lecRow + 3, 3).FormulaA1 = $"=IFERROR(MIN({bal}),\"—\")";
			}
			if (localFives.Count > 0) {
				int lq = qRows.Count + 1;
				string qn = "Quintetos!$B$2:$B$" + lq, qr = "Quintetos!$O$2:$O$" + lq;
				rs.Cell (lecRow + 4, 2).FormulaA1 = $"=IFERROR(INDEX({qn},MATCH(MAX({qr}),{qr},0)),\"—\")";
				rs.Cell (lecRow + 4, 3).FormulaA1 = $"=IFERROR(MAX({qr}),\"—\")";
			}
			foreach (int rr in new[] { lecRow + 1, lecRow + 2, lecRow + 3, lecRow + 4 }) {
				rs.Cell (rr, 3).Style.NumberFormat.Format = "0.0";
				rs.Cell (rr, 2).Style.Font.Bold = true;
			}
			rs.Cell (lecRow + 3, 3).Style.NumberFormat.Format = "+0;-0;0";

			// 5. Línea Temporal: un evento por fila, en orden de partido (el minuto queda en blanco con crono sin lecturas)
			var log = EventLog ();
			var ls = wb.Worksheets.Add ("Línea Temporal");
			var lFormats = new Dictionary<int, string> { { 8, ExcelStyle.Clock }, { 9, ExcelStyle.Clock }, { 10, ExcelStyle.Clock } };
			var logRange = ExcelStyle.Table (ls, 1, new[] { "Minuto", "Tramo", "Parte", "Bloque", "Categoría", "Evento", "Jugadores", "Zona",
					"Inicio en vídeo", "Fin en vídeo", "Duración", "Vídeo" },
				log.Select (x => new object[] { x.Minute, x.Span, x.Period, x.Group, x.Category, x.Category, x.Players.Length == 0 ? "—" : x.Players, x.Zone,
					ExcelStyle.Days (x.StartMs), ExcelStyle.Days (x.StopMs), ExcelStyle.Days (Math.Max (0, x.StopMs - x.StartMs)), x.Video }),
				lFormats, freeze: true);
			ExcelStyle.Fit (ls);

			// 5b. Eventos por minuto: tabla dinámica sobre la línea temporal; arriba se eligen los eventos que se quieren ver
			var ps = wb.Worksheets.Add ("Eventos por minuto");
			if (log.Count == 0)
				ps.Cell (1, 1).Value = "Aún no hay eventos en este partido.";
			else {
				ps.Cell (1, 1).Value = "Elija arriba los eventos (filtro «Evento», con «Seleccionar varios elementos»), el bloque o la parte. " +
					"Cada tramo de 5 minutos se despliega en el minuto, el evento y los jugadores.";
				ps.Cell (1, 1).Style.Font.Italic = true;
				var pt = ps.PivotTables.Add ("EventosPorMinuto", ps.Cell (7, 1), logRange);
				pt.ReportFilters.Add ("Evento");
				pt.ReportFilters.Add ("Bloque");
				pt.ReportFilters.Add ("Parte");
				pt.RowLabels.Add ("Tramo");
				pt.RowLabels.Add ("Minuto");
				pt.RowLabels.Add ("Categoría");
				pt.RowLabels.Add ("Jugadores");
				pt.Values.Add ("Categoría", "Nº de eventos").SetSummaryFormula (ClosedXML.Excel.XLPivotSummary.Count);
				pt.SetShowGrandTotalsColumns (false);
				pt.RowHeaderCaption = "Tramo · minuto · evento · jugadores";
				ps.Column (1).Width = 34;
			}

			// 6. Mapas de Calor: tres pistas en PNG con el mismo dibujo que la pantalla (manchas y puntos por categoría)
			var hs = wb.Worksheets.Add ("Mapas de Calor");
			hs.Cell (1, 1).Value = "Mapas del campo (40×20 m): cada punto es un evento con posición; el color indica la categoría.";
			hs.Cell (1, 1).Style.Font.Bold = true;
			int row = 3;
			foreach (var map in rep.Maps) {
				hs.Cell (row, 1).Value = map.Title + " (" + map.Count + " eventos)";
				hs.Cell (row, 1).Style.Font.Bold = true;
				var stream = new System.IO.MemoryStream (map.Png);
				streams.Add (stream);
				hs.AddPicture (stream, map.Title).MoveTo (hs.Cell (row + 1, 1)).Scale (0.6);
				row += 26;
			}

			foreach (var ws in wb.Worksheets)
				ws.ShowGridLines = false;
			wb.SaveAs (output);
			foreach (var s in streams)
				s.Dispose ();
		}

		/// <summary>CSV con separador «;» (Excel en español lo abre directamente).</summary>
		public string ToCsv ()
		{
			var sb = new StringBuilder ("Categoría;Eventos;Porcentaje;Tiempo total (s);Duración media (s)\r\n");
			foreach (var r in Rows)
				sb.AppendFormat (CultureInfo.GetCultureInfo ("es-ES"), "{0};{1};{2};{3:0.0};{4:0.0}\r\n", r.Name.Replace (";", ","), r.Count,
					r.Share.Replace (" %", "").Replace ("—", ""), r.TotalMs / 1000, r.Count == 0 ? 0 : r.TotalMs / 1000 / r.Count);
			return sb.ToString ();
		}
	}

	/// <summary>Entrada de la leyenda del mapa del campo.</summary>
	public class LegendItem
	{
		public string Name { get; set; }
		public int Count { get; set; }
		public string Color { get; set; }
		public Avalonia.Media.IBrush Brush => Avalonia.Media.Color.TryParse (Color ?? "", out var c) ? new Avalonia.Media.SolidColorBrush (c) : Avalonia.Media.Brushes.Gray;
	}
}
