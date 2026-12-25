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
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Futsal5Lab.Core.Store;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Resumen de un partido dentro de la temporada.</summary>
	public class SeasonMatch
	{
		public string Title { get; set; }
		public string Date { get; set; }
		public int LocalGoals { get; set; }
		public int VisitorGoals { get; set; }
		public int Events { get; set; }
		public string Score => LocalGoals + " – " + VisitorGoals;
	}

	/// <summary>Agregación de partidos de una temporada (sumas por categoría y por jugador).</summary>
	public static class SeasonTotals
	{
		/// <summary>Partidos cuyo campo Temporada coincide (sin distinguir mayúsculas ni espacios sobrantes).</summary>
		public static List<ProjectDescription> OfSeason (IEnumerable<ProjectDescription> all, string season)
		{
			string wanted = (season ?? "").Trim ();
			if (wanted.Length == 0)
				return new List<ProjectDescription> ();
			return all.Where (d => string.Equals ((d.Season ?? "").Trim (), wanted, StringComparison.OrdinalIgnoreCase))
				.OrderBy (d => d.MatchDate).ToList ();
		}

		/// <summary>Eventos de juego de un partido agrupados por categoría (sin los cambios de jugadores).</summary>
		public static List<StatRow> CategoriesOf (Project p) =>
			p.Timeline.Where (e => !(e is StatEvent))
				.GroupBy (e => e.EventType?.Name ?? "(sin tipo)")
				.Select (g => new StatRow {
					Name = g.Key, Count = g.Count (),
					TotalMs = g.Sum (e => Math.Max (0, e.Stop.MSeconds - e.Start.MSeconds))
				})
				.OrderByDescending (r => r.Count).ThenBy (r => r.Name).ToList ();

		public static List<StatRow> Categories (IEnumerable<IEnumerable<StatRow>> matches) =>
			matches.SelectMany (m => m).GroupBy (r => r.Name)
				.Select (g => new StatRow { Name = g.Key, Count = g.Sum (r => r.Count), TotalMs = g.Sum (r => r.TotalMs) })
				.OrderByDescending (r => r.Count).ThenBy (r => r.Name).ToList ();

		public static List<PlayerStatRow> Players (IEnumerable<IEnumerable<PlayerStatRow>> matches) =>
			matches.SelectMany (m => m).GroupBy (p => p.Label)
				.Select (g => new PlayerStatRow {
					Label = g.Key,
					Events = g.Sum (p => p.Events), Shots = g.Sum (p => p.Shots), OnTarget = g.Sum (p => p.OnTarget),
					Goals = g.Sum (p => p.Goals), Losses = g.Sum (p => p.Losses), Recoveries = g.Sum (p => p.Recoveries),
					FoulsCommitted = g.Sum (p => p.FoulsCommitted), FoulsReceived = g.Sum (p => p.FoulsReceived),
					Saves = g.Sum (p => p.Saves)
				})
				.OrderByDescending (p => p.Events).ThenBy (p => p.Label).ToList ();

		/// <summary>Libro Excel: hojas Partidos, Categorías y Jugadores (valores, sin fórmulas).</summary>
		public static void WriteExcel (Stream output, List<SeasonMatch> matches, List<StatRow> categories, List<PlayerStatRow> players, List<EvolutionMatch> evolution = null)
		{
			using var wb = new ClosedXML.Excel.XLWorkbook ();

			var ws = wb.Worksheets.Add ("Partidos");
			Header (ws, "Partido", "Fecha", "Resultado", "Eventos");
			for (int i = 0; i < matches.Count; i++) {
				var m = matches [i];
				int r = i + 2;
				ws.Cell (r, 1).Value = m.Title;
				ws.Cell (r, 2).Value = m.Date;
				ws.Cell (r, 3).Value = m.Score;
				ws.Cell (r, 4).Value = m.Events;
			}

			ws = wb.Worksheets.Add ("Categorías");
			Header (ws, "Categoría", "Eventos", "Tiempo total");
			for (int i = 0; i < categories.Count; i++) {
				ws.Cell (i + 2, 1).Value = categories [i].Name;
				ws.Cell (i + 2, 2).Value = categories [i].Count;
				ws.Cell (i + 2, 3).Value = categories [i].Total;
			}

			ws = wb.Worksheets.Add ("Jugadores");
			Header (ws, "Jugador", "Eventos", "Tiros", "A puerta", "Goles", "Pérdidas", "Recuperaciones", "Faltas cometidas", "Faltas recibidas", "Paradas");
			for (int i = 0; i < players.Count; i++) {
				var p = players [i];
				int r = i + 2;
				ws.Cell (r, 1).Value = p.Label;
				ws.Cell (r, 2).Value = p.Events;
				ws.Cell (r, 3).Value = p.Shots;
				ws.Cell (r, 4).Value = p.OnTarget;
				ws.Cell (r, 5).Value = p.Goals;
				ws.Cell (r, 6).Value = p.Losses;
				ws.Cell (r, 7).Value = p.Recoveries;
				ws.Cell (r, 8).Value = p.FoulsCommitted;
				ws.Cell (r, 9).Value = p.FoulsReceived;
				ws.Cell (r, 10).Value = p.Saves;
			}

			if (evolution?.Count > 0) {
				ws = wb.Worksheets.Add ("Evolución");
				Header (ws, new [] { "Dato" }.Concat (evolution.Select (m => m.Label.Replace ('\n', ' '))).Append ("Media").ToArray ());
				var rows = Evolution.Rows (evolution);
				for (int i = 0; i < rows.Count; i++) {
					ws.Cell (i + 2, 1).Value = rows [i].Name;
					for (int c = 0; c < rows [i].Values.Count; c++)
						ws.Cell (i + 2, c + 2).Value = rows [i].Values [c];
					ws.Cell (i + 2, evolution.Count + 2).Value = Math.Round (rows [i].Average, 1);
				}
				ws.Columns ().AdjustToContents ();
			}

			wb.SaveAs (output);
		}

		static void Header (ClosedXML.Excel.IXLWorksheet ws, params string [] names)
		{
			for (int c = 0; c < names.Length; c++) {
				ws.Cell (1, c + 1).Value = names [c];
				ws.Cell (1, c + 1).Style.Font.Bold = true;
			}
		}
	}

	/// <summary>Estadísticas de temporada: elige una temporada (campo Temporada de los partidos) y suma sus partidos.</summary>
	public partial class SeasonViewModel : ObservableObject
	{
		readonly ProjectsViewModel projects;

		public SeasonViewModel (ProjectsViewModel projects)
		{
			this.projects = projects;
			Reload ();
		}

		public List<string> Seasons { get; private set; } = new List<string> ();

		[ObservableProperty] string selectedSeason;
		[ObservableProperty] List<SeasonMatch> matches = new List<SeasonMatch> ();
		[ObservableProperty] List<StatRow> categories = new List<StatRow> ();
		[ObservableProperty] List<PlayerStatRow> players = new List<PlayerStatRow> ();
		[ObservableProperty] string summary;

		// --- Evolución: el mismo dato (o dos) partido a partido ---
		static readonly EvolutionMetric NONE = new EvolutionMetric ("(nada más)", null);
		List<EvolutionMatch> evolution = new List<EvolutionMatch> ();
		[ObservableProperty] List<EvolutionMetric> metrics = Evolution.Main.ToList ();
		[ObservableProperty] List<EvolutionMetric> compareMetrics = Evolution.Main.Prepend (NONE).ToList ();
		[ObservableProperty] EvolutionMetric metric = Evolution.Main [0];
		[ObservableProperty] EvolutionMetric compareMetric = Evolution.Main [1];
		[ObservableProperty] List<EvolutionBar> bars = new List<EvolutionBar> ();
		[ObservableProperty] List<EvolutionRow> evolutionRows = new List<EvolutionRow> ();
		public List<string> EvolutionHeads => evolution.Select (m => m.Label).ToList ();
		public bool Comparing => CompareMetric?.Categories != null;
		partial void OnMetricChanged (EvolutionMetric value) => UpdateBars ();
		partial void OnCompareMetricChanged (EvolutionMetric value) => UpdateBars ();

		void UpdateBars ()
		{
			// Al cambiar la lista de datos, el ComboBox pasa un momento por null
			if (Metric != null)
				Bars = evolution.Select (m => new EvolutionBar (m.Label, m.Sum (Metric.Categories), Comparing ? m.Sum (CompareMetric.Categories) : null)).ToList ();
			OnPropertyChanged (nameof (Comparing));
		}

		void SetEvolution (List<EvolutionMatch> list)
		{
			evolution = list;
			string a = Metric?.Name, b = CompareMetric?.Name;
			Metrics = Evolution.Metrics (list);
			CompareMetrics = Metrics.Prepend (NONE).ToList ();
			Metric = Metrics.FirstOrDefault (m => m.Name == a) ?? Metrics [0];
			CompareMetric = CompareMetrics.FirstOrDefault (m => m.Name == b) ?? NONE;
			UpdateBars ();
			EvolutionRows = Evolution.Rows (list);
			OnPropertyChanged (nameof (EvolutionHeads));
		}

		public bool HasPlayers => Players?.Count > 0;
		partial void OnPlayersChanged (List<PlayerStatRow> value) => OnPropertyChanged (nameof (HasPlayers));
		/// <summary>Hay partidos en la temporada elegida: sin ellos no hay nada que exportar.</summary>
		public bool HasMatches => Matches?.Count > 0;
		partial void OnMatchesChanged (List<SeasonMatch> value) => OnPropertyChanged (nameof (HasMatches));
		partial void OnSelectedSeasonChanged (string value) => Calculate ();

		/// <summary>Vuelve a leer las temporadas disponibles (tras crear, editar o borrar partidos).</summary>
		public void Reload ()
		{
			var all = projects?.Projects ?? new System.Collections.ObjectModel.ObservableCollection<ProjectDescription> ();
			Seasons = all.Select (d => (d.Season ?? "").Trim ()).Where (s => s.Length > 0)
				.Distinct (StringComparer.OrdinalIgnoreCase).OrderBy (s => s).ToList ();
			OnPropertyChanged (nameof (Seasons));
			var pick = SelectedSeason != null && Seasons.Contains (SelectedSeason) ? SelectedSeason : Seasons.FirstOrDefault ();
			if (pick == SelectedSeason)
				Calculate (); // sin cambio de selección no salta OnSelectedSeasonChanged (p. ej. sin temporadas: null → null)
			else
				SelectedSeason = pick;
		}

		public void Calculate ()
		{
			var descs = SeasonTotals.OfSeason (projects?.Projects ?? Enumerable.Empty<ProjectDescription> (), SelectedSeason);
			var list = new List<SeasonMatch> ();
			var cats = new List<IEnumerable<StatRow>> ();
			var pls = new List<IEnumerable<PlayerStatRow>> ();
			var parts = new List<(ProjectDescription, List<StatRow>)> ();
			foreach (var d in descs) {
				var p = projects.Services.DB.GetProject (d.ProjectID);
				if (p == null)
					continue;
				var c = SeasonTotals.CategoriesOf (p);
				cats.Add (c);
				parts.Add ((d, c));
				// Jugadores: mismas cifras que la pestaña Estadísticas de ese partido (sin panel de etiquetado)
				pls.Add (new StatisticsViewModel (p, new List<TagButtonViewModel> ()).PlayerRows ?? new List<PlayerStatRow> ());
				list.Add (new SeasonMatch {
					Title = (d.LocalName ?? "Local") + " – " + (d.VisitorName ?? "Visitante"),
					Date = d.MatchDate.ToLocalTime ().ToString ("dd/MM/yyyy"), // MatchDate se guarda en UTC
					// Del propio partido (la ficha guardada podía estar desfasada y mostrar 0 – 0)
					LocalGoals = p.Timeline.Count (e => e.EventType?.Name == Lineups.GOAL_FOR),
					VisitorGoals = p.Timeline.Count (e => e.EventType?.Name == Lineups.GOAL_AGAINST),
					Events = c.Sum (r => r.Count)
				});
			}
			Matches = list;
			Categories = SeasonTotals.Categories (cats);
			Players = SeasonTotals.Players (pls);
			SetEvolution (Evolution.Matches (parts));
			Summary = SelectedSeason == null ? "Ningún partido tiene temporada: rellénala en Proyectos, en el partido seleccionado."
				: list.Count + " partidos · " + Categories.Sum (c => c.Count) + " eventos";
		}

		/// <summary>Exporta la temporada actual a un libro Excel.</summary>
		public void SaveExcel (Stream output) => SeasonTotals.WriteExcel (output, Matches, Categories, Players, evolution);
	}
}
