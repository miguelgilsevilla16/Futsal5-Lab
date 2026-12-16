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
using System.Globalization;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using AnalizadorMatch.App.Export;
using AnalizadorMatch.Core.Store;

namespace AnalizadorMatch.App.ViewModels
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

		static readonly string[] shotNames = { "Tiro", "Tiro a puerta", "Tiro bloqueado" };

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
		}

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
				int onTarget = N ("Tiro a puerta"), shots = N ("Tiro") + N ("Tiro bloqueado") + onTarget;
				parts.Add (string.Format ("Tiros: {0} ({1} a puerta{2})", shots, onTarget,
					shots == 0 ? "" : ", " + (100 * onTarget / shots) + " %"));
			}
			if (list.Any (r => r.Name == "Tiro rival" || r.Name == "Parada"))
				parts.Add (string.Format ("Tiros rival: {0} · Paradas: {1}", N ("Tiro rival"), N ("Parada")));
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
					Shots = C (evs, shotNames), OnTarget = C (evs, "Tiro a puerta"), Goals = C (evs, "Gol a favor"),
					Losses = C (evs, "Pérdida"), Recoveries = C (evs, "Recuperación"), FoulsCommitted = C (evs, "Falta cometida"),
					FoulsReceived = C (evs, "Falta recibida"), Saves = C (evs, "Parada")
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

		/// <summary>
		/// Libro Excel de informe: Resumen y Equipo (banner, tarjetas KPI, comparativa y gráficos), Jugadores,
		/// Quintetos, Minutos (con gráfico de la plantilla), Línea Temporal y Mapas de Calor.
		/// Minutos y quintetos siempre usan el minuto de partido (crono si hay, tiempo corrido si no).
		/// </summary>
		public void SaveExcel (System.IO.Stream output)
		{
			using var wb = new ClosedXML.Excel.XLWorkbook ();
			var desc = project.Description;
			var items = Items ();
			var lineups = LineupProjects ();
			var streams = new List<System.IO.MemoryStream> ();
			int N (params string[] names) => names.Sum (n => Rows.FirstOrDefault (r => r.Name == n)?.Count ?? 0);
			string local = desc.LocalName ?? "Local", visitor = desc.VisitorName ?? "Visitante";

			// Inserta un gráfico PNG a su tamaño natural y devuelve las filas que ocupa (para apilar gráficos sin solaparse)
			int Place (ClosedXML.Excel.IXLWorksheet ws, byte[] png, int row, int col, string name)
			{
				var stream = new System.IO.MemoryStream (png);
				streams.Add (stream);
				ws.AddPicture (stream, name).MoveTo (ws.Cell (row, col));
				using var bmp = SkiaSharp.SKBitmap.Decode (png);
				return (int)Math.Ceiling (bmp.Height / 20.0) + 2;
			}

			// 1. Resumen y Equipo: banner del partido, tarjetas KPI, comparativa y gráficos a la derecha
			var rs = wb.Worksheets.Add ("Resumen y Equipo");
			long videoMs = desc.FileSet?.Sum (f => f.Duration?.MSeconds ?? 0) ?? 0;
			ExcelStyle.Banner (rs, 1, 10, local + " – " + visitor, 18);
			var subtitle = new[] { desc.Competition, desc.MatchDate.ToString ("dd/MM/yyyy"), "Tiempo analizado " + TimeSpan.FromMilliseconds (videoMs).ToString (@"h\:mm\:ss") };
			ExcelStyle.Banner (rs, 2, 10, string.Join ("   ·   ", subtitle.Where (x => !string.IsNullOrWhiteSpace (x))), 11, bold: false);

			int goalsFor = N ("Gol a favor"), goalsAgainst = N ("Gol en contra");
			int shots = N ("Tiro", "Tiro a puerta", "Tiro bloqueado"), onTarget = N ("Tiro a puerta");
			int losses = N ("Pérdida"), recoveries = N ("Recuperación");
			int fouls = N ("Falta cometida"), foulsReceived = N ("Falta recibida");
			int rivalShots = N ("Tiro rival", "Tiro a puerta rival"), rivalOnTarget = N ("Tiro a puerta rival");
			int pct = shots == 0 ? 0 : (int)Math.Round (100.0 * onTarget / shots);
			ExcelStyle.Cards (rs, 4, new (string, string, string)[] {
				("GOLES · LOCAL – VISITANTE", goalsFor + " – " + goalsAgainst, local + " – " + visitor),
				("TIROS · A PUERTA", shots + " · " + onTarget, onTarget + " a puerta (" + pct + " %)"),
				("PÉRDIDAS", losses.ToString (), "Recuperaciones: " + recoveries),
				("RECUPERACIONES", recoveries.ToString (), "Balance: " + (recoveries - losses).ToString ("+0;-0;0")),
				("FALTAS COMETIDAS · RECIBIDAS", fouls + " · " + foulsReceived, "Recibidas: " + foulsReceived),
			});

			// Nuestro equipo frente al rival. Las pérdidas y recuperaciones del rival no se registran: celda vacía.
			int teamRow = 8;
			var teamRange = ExcelStyle.Table (rs, teamRow, new[] { "Concepto", "Nuestro equipo", "Rival" }, new object[][] {
				new object[] { "Goles", goalsFor, goalsAgainst },
				new object[] { "Tiros", shots, rivalShots },
				new object[] { "Tiros a puerta", onTarget, rivalOnTarget },
				new object[] { "Paradas", N ("Parada", "Parada de tiro a puerta"), null },
				new object[] { "Pérdidas", losses, null },
				new object[] { "Recuperaciones", recoveries, null },
				new object[] { "Faltas (cometidas por cada equipo)", fouls, foulsReceived },
			}, filter: false);

			// Gráficos a la derecha de las tablas, apilados: comparativa y distribución de categorías
			int next = teamRow;
			next += Place (rs, AnalizadorMatch.App.Export.ChartRenderer.Compare ("Nuestro equipo frente al rival",
				new[] { "Tiros", "Tiros a puerta", "Pérdidas", "Recuperaciones", "Faltas" },
				new double?[] { shots, onTarget, losses, recoveries, fouls },
				new double?[] { rivalShots, rivalOnTarget, null, null, foulsReceived }, local, visitor), next, 8, "Comparativa");
			var bars = Rows.Where (r => r.Count > 0).OrderByDescending (r => r.Count)
				.Select (r => new AnalizadorMatch.App.Export.ChartBar (r.Name, r.Count, r.Color)).ToList ();
			if (bars.Count > 0)
				next += Place (rs, AnalizadorMatch.App.Export.ChartRenderer.Bars ("Distribución de acciones del partido", bars), next, 8, "Categorías");

			int catRow = teamRange.LastRow ().RowNumber () + 3;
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
			ExcelStyle.Fit (rs);

			// 2. Jugadores: toda la plantilla que ha estado en pista (aunque no tenga eventos) con sus minutos
			var js = wb.Worksheets.Add ("Jugadores");
			var localMinutes = Lineups.Players (lineups, false);
			var minutesOf = localMinutes.ToDictionary (x => x.Label, x => x.Ms);
			var jRows = PlayerRows.Select (x => new object[] { x.Label, ExcelStyle.Days (minutesOf.GetValueOrDefault (x.Label)), x.Events, x.Shots, x.OnTarget,
				x.Goals, x.Losses, x.Recoveries, x.FoulsCommitted, x.FoulsReceived, x.Saves }).ToList ();
			var withEvents = new HashSet<string> (PlayerRows.Select (x => x.Label));
			foreach (var m in localMinutes.Where (m => !withEvents.Contains (m.Label)))
				jRows.Add (new object[] { m.Label, ExcelStyle.Days (m.Ms), 0, 0, 0, 0, 0, 0, 0, 0, 0 });
			var jFormats = new Dictionary<int, string> { { 1, ExcelStyle.Clock } };
			var jRange = ExcelStyle.Table (js, 1, new[] { "Jugador", "Minutos", "Eventos", "Tiros", "A puerta", "Goles", "Pérdidas", "Recuperaciones", "Faltas cometidas", "Faltas recibidas", "Paradas" },
				jRows, jFormats, freeze: true);
			if (jRows.Count > 0) {
				int total = jRange.LastRow ().RowNumber () + 1;
				ExcelStyle.SumRow (js, total, 2, jRange.LastRow ().RowNumber (), 11, new[] { 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 });
				js.Cell (total, 2).Style.NumberFormat.Format = ExcelStyle.Clock;
			}
			ExcelStyle.Fit (js);

			// 3. Quintetos y 4. Minutos: local y visitante en la misma hoja, con columna «Equipo»
			var qs = wb.Worksheets.Add ("Quintetos");
			var qRows = new List<object[]> ();
			var ms = wb.Worksheets.Add ("Minutos");
			var mRows = new List<object[]> ();
			foreach (bool visitorTeam in new[] { false, true }) {
				string team = visitorTeam ? "Visitante" : "Local";
				foreach (var x in Lineups.Fives (lineups, visitorTeam))
					qRows.Add (new object[] { team, x.Label, ExcelStyle.Days (x.Ms), x.Ms / 1000, x.For, x.Against, x.For - x.Against });
				foreach (var x in Lineups.Players (lineups, visitorTeam))
					mRows.Add (new object[] { team, x.Label, ExcelStyle.Days (x.Ms), x.Ms / 1000, x.For, x.Against, x.For - x.Against });
			}
			var qFormats = new Dictionary<int, string> { { 2, ExcelStyle.Clock } };
			var qRange = ExcelStyle.Table (qs, 1, new[] { "Equipo", "Quinteto (dorsales)", "Minutos", "Segundos juntos", "Goles a favor", "Goles en contra", "+/−" },
				qRows.Count > 0 ? qRows : new List<object[]> { new object[] { null, "Sin quinteto registrado en el partido" } }, qFormats, freeze: true);
			if (qRows.Count > 0)
				ExcelStyle.Balance (qs.Range (2, 7, qRange.LastRow ().RowNumber (), 7));
			ExcelStyle.Fit (qs);

			var mFormats = new Dictionary<int, string> { { 2, ExcelStyle.Clock } };
			var mRange = ExcelStyle.Table (ms, 1, new[] { "Equipo", "Jugador", "Minutos", "Segundos jugados", "Goles a favor en pista", "Goles en contra en pista", "+/−" },
				mRows.Count > 0 ? mRows : new List<object[]> { new object[] { null, "Sin quinteto registrado en el partido" } }, mFormats, freeze: true);
			if (mRows.Count > 0)
				ExcelStyle.Balance (ms.Range (2, 7, mRange.LastRow ().RowNumber (), 7));
			ExcelStyle.Fit (ms);
			// Gráfico de minutos de la plantilla local (las barras muestran mm:ss)
			var squadBars = localMinutes.Select (x => new AnalizadorMatch.App.Export.ChartBar (x.Label, x.Ms / 60000.0, "#1E293B", x.Minutes)).ToList ();
			if (squadBars.Count > 0)
				Place (ms, AnalizadorMatch.App.Export.ChartRenderer.Bars ("Minutos jugados · " + local, squadBars), 1, 9, "Minutos");

			// 5. Línea Temporal: un evento por fila; el minuto de partido queda en blanco con crono sin lecturas
			var ls = wb.Worksheets.Add ("Línea Temporal");
			var lFormats = new Dictionary<int, string> { { 2, ExcelStyle.Clock }, { 3, ExcelStyle.Clock }, { 4, ExcelStyle.Clock } };
			ExcelStyle.Table (ls, 1, new[] { "Minuto", "Categoría", "Inicio en vídeo", "Fin en vídeo", "Duración", "Parte", "Jugadores", "Vídeo", "Zona" },
				items.Select (x => {
					var e = x.E;
					var mt = MatchTime.At (x.P, (e.EventTime ?? e.Start).MSeconds);
					string minute = MatchTime.ClockPending (x.P) ? "" : MatchTime.Minute (x.P, e);
					return new object[] {
						minute, e.EventType.Name,
						ExcelStyle.Days (e.Start.MSeconds), ExcelStyle.Days (e.Stop.MSeconds),
						ExcelStyle.Days (Math.Max (0, e.Stop.MSeconds - e.Start.MSeconds)), mt == null ? "" : mt.Period + "ª parte",
						string.Join (", ", (e.Players ?? new List<Player> ()).Select (pl => (pl.Number + " " + pl.Name).Trim ())),
						System.IO.Path.GetFileName (x.P.Description?.FileSet?.FirstOrDefault ()?.FilePath ?? ""),
						ZoneViewModel.Of (e) is AnalizadorMatch.Core.Common.Point z ? ZoneViewModel.Label (z.X, z.Y) : "" };
				}), lFormats, freeze: true);
			ExcelStyle.Fit (ls);

			// 6. Mapas de Calor: tres pistas en PNG con el mismo dibujo que la pantalla (manchas y puntos por categoría)
			var hs = wb.Worksheets.Add ("Mapas de Calor");
			hs.Cell (1, 1).Value = "Mapas del campo (40×20 m): cada punto es un evento con posición; el color indica la categoría.";
			hs.Cell (1, 1).Style.Font.Bold = true;
			var colors = buttons.GroupBy (b => b.Name).ToDictionary (g => g.Key, g => g.First ().Color);
			string ColorOf (TimelineEvent e) => colors.TryGetValue (e.EventType?.Name ?? "", out var c) ? c : "#E8A33D";
			var located = items.Select (x => (x.E, Pt: ZoneViewModel.Of (x.E))).Where (x => x.Pt != null).ToList ();
			var maps = new (string Title, Func<TimelineEvent, bool> Pick)[] {
				("Actividad general del equipo", e => true),
				("Tiros y finalización", e => shotNames.Contains (e.EventType?.Name) || e.EventType?.Name == "Gol a favor"),
				("Pérdidas y recuperaciones", e => e.EventType?.Name == "Pérdida" || e.EventType?.Name == "Recuperación"),
			};
			int row = 3;
			foreach (var (title, pick) in maps) {
				var sel = located.Where (x => pick (x.E)).ToList ();
				var dots = sel.Select (x => new AnalizadorMatch.App.Export.MapDot (x.Pt.X, x.Pt.Y, ColorOf (x.E))).ToList ();
				var legend = sel.GroupBy (x => x.E.EventType?.Name ?? "Sin tipo").OrderByDescending (g => g.Count ())
					.Select (g => new AnalizadorMatch.App.Export.MapLegend (g.Key, ColorOf (g.First ().E), g.Count ())).ToList ();
				int Third (int k) => sel.Count (x => (int)Math.Min (2, x.Pt.X * 3) == k);
				string summary = title + " · " + (sel.Count == 0 ? "ningún evento con posición." :
					string.Format ("{0} eventos · campo propio {1} · zona media {2} · campo rival {3}", sel.Count, Third (0), Third (1), Third (2)));
				hs.Cell (row, 1).Value = title + " (" + sel.Count + " eventos)";
				hs.Cell (row, 1).Style.Font.Bold = true;
				var stream = new System.IO.MemoryStream (AnalizadorMatch.App.Export.PitchMapRenderer.Render ("Mapa de estadísticas", dots, legend, summary));
				streams.Add (stream);
				hs.AddPicture (stream, title).MoveTo (hs.Cell (row + 1, 1)).Scale (0.6);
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
