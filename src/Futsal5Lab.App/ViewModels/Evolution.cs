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
using Futsal5Lab.App.Templates;
using Futsal5Lab.Core.Store;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Un partido en la evolución: rival, fecha y eventos por categoría (con las dos partes sumadas).</summary>
	public class EvolutionMatch
	{
		public string Rival { get; set; }
		public DateTime Date { get; set; }
		public Dictionary<string, int> Counts { get; set; } = new Dictionary<string, int> ();
		public string Label => Rival + "\n" + Date.ToLocalTime ().ToString ("dd/MM");
		public int Sum (IEnumerable<string> names) => names.Sum (n => Counts.GetValueOrDefault (n));
	}

	/// <summary>Dato que se compara entre partidos: suma de unas categorías.</summary>
	public record EvolutionMetric (string Name, string [] Categories)
	{
		public override string ToString () => Name;
	}

	/// <summary>Fila de la tabla de comparación: un valor por partido y la media.</summary>
	public record EvolutionRow (string Name, List<int> Values, double Average)
	{
		public string AverageText => Average.ToString ("0.0", System.Globalization.CultureInfo.GetCultureInfo ("es-ES"));
	}

	/// <summary>Barra(s) de un partido en la gráfica.</summary>
	public record EvolutionBar (string Label, int A, int? B);

	public static class Evolution
	{
		static string [] Group (string title) => FutsalTemplate.Groups.First (g => g.Title == title).Names;

		/// <summary>Datos principales, con las mismas reglas que Estadísticas (un gol cuenta como tiro a puerta).</summary>
		public static readonly EvolutionMetric [] Main = {
			new ("Goles a favor", new [] { Lineups.GOAL_FOR }),
			new ("Goles en contra", new [] { Lineups.GOAL_AGAINST }),
			new ("Tiros", StatisticsViewModel.shotNames),
			new ("Tiros a puerta", StatisticsViewModel.onTargetNames),
			new ("Tiros del rival", StatisticsViewModel.rivalShotNames),
			new ("Tiros a puerta del rival", StatisticsViewModel.rivalOnTargetNames),
			new ("Pérdidas", new [] { "Pérdida" }),
			new ("Recuperaciones", new [] { "Recuperación" }),
			new ("ABP ofensivas", Group ("ABP ofensivas")),
			new ("ABP defensivas", Group ("ABP defensivas")),
			new ("Faltas cometidas", new [] { "Falta cometida" }),
			new ("Faltas recibidas", new [] { "Falta recibida" }),
		};

		/// <summary>Junta los partidos por orden de fecha. Las dos partes de un partido partido en dos vídeos cuentan como uno.</summary>
		public static List<EvolutionMatch> Matches (IEnumerable<(ProjectDescription Desc, List<StatRow> Categories)> parts)
		{
			var list = new List<EvolutionMatch> ();
			var byId = new Dictionary<Guid, EvolutionMatch> ();
			foreach (var (d, cats) in parts.OrderBy (x => x.Desc.MatchDate)) {
				if (d.MatchPartner == Guid.Empty || !byId.TryGetValue (d.MatchPartner, out var m)) {
					m = new EvolutionMatch { Rival = d.VisitorName ?? "Visitante", Date = d.MatchDate };
					list.Add (m);
				}
				byId [d.ProjectID] = m;
				foreach (var c in cats)
					m.Counts [c.Name] = m.Counts.GetValueOrDefault (c.Name) + c.Count;
			}
			return list;
		}

		/// <summary>Datos que se pueden elegir: los principales y cada categoría usada que no sea ya uno de ellos.</summary>
		public static List<EvolutionMetric> Metrics (List<EvolutionMatch> matches)
		{
			var single = Main.Where (m => m.Categories.Length == 1).Select (m => m.Categories [0]).ToHashSet ();
			return Main.Concat (matches.SelectMany (m => m.Counts.Keys).Distinct ().Where (n => !single.Contains (n)).OrderBy (n => n)
				// «Tiro» suelto se distingue de «Tiros» (la suma de todos)
				.Select (n => new EvolutionMetric (Main.Any (x => x.Name == n) ? n + " (evento)" : n, new [] { n }))).ToList ();
		}

		public static List<EvolutionRow> Rows (List<EvolutionMatch> matches) =>
			matches.Count == 0 ? new List<EvolutionRow> () :
				Main.Select (x => (x.Name, V: matches.Select (m => m.Sum (x.Categories)).ToList ()))
					.Select (x => new EvolutionRow (x.Name, x.V, x.V.Average ())).ToList ();
	}
}
