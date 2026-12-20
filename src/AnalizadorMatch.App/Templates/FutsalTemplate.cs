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
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;

namespace AnalizadorMatch.App.Templates
{
	/// <summary>
	/// Plantilla propia de fútbol sala. Duraciones tomadas de la plantilla futsal.lct del
	/// usuario (se pulsa al terminar la jugada: segundos antes, 0 después), más ABP de banda
	/// corta/media/larga y saque de meta.
	/// </summary>
	public static class FutsalTemplate
	{
		public const string NAME = "Fútbol sala";

		// (nombre, color, antes s, después s, tecla, modificador)
		static readonly (string, string, int, int, string, string)[] categories = {
			// Ataque
			("Salida de presión", "#5E9C5E", 10, 0, "s", null),
			("Ataque posicional corto", "#4E92A8", 12, 0, "q", null),
			("Ataque posicional largo", "#4E92A8", 20, 0, "w", null),
			("Transición ofensiva", "#8A6DB0", 10, 0, "t", null),
			("5x4 corto", "#C25450", 12, 0, "z", null),
			("5x4 largo", "#C25450", 20, 0, "x", null),
			("3x4", "#C25450", 14, 0, "u", null),
			// Defensa
			("Defensa alta", "#B8B05A", 14, 0, "h", null),
			("Defensa posicional corta", "#9A9A55", 10, 0, "j", null),
			("Defensa posicional larga", "#9A9A55", 20, 0, "k", null),
			("Transición defensiva", "#7A5EA0", 10, 0, "y", null),
			("4x5 corto", "#A84A47", 14, 0, "c", null),
			("4x5 largo", "#A84A47", 20, 0, "v", null),
			("4x3", "#A84A47", 14, 0, "i", null),
			// ABP defensivas
			("Defensa banda", "#A87A3B", 8, 0, "1", "Shift_L"),
			("Defensa córner", "#A87A3B", 8, 0, "4", "Shift_L"),
			("Defensa falta", "#A87A3B", 8, 0, "5", "Shift_L"),
			// ABP ofensivas
			("Banda corta", "#D3963B", 8, 0, "1", null),
			("Banda media", "#D3963B", 8, 0, "2", null),
			("Banda larga", "#D3963B", 8, 0, "3", null),
			("Córner", "#D3963B", 8, 0, "4", null),
			("Falta", "#D3963B", 8, 0, "5", null),
			("10 metros", "#D3963B", 2, 5, "6", null),
			("Penalti", "#D3963B", 2, 5, "7", null),
			("Saque de meta", "#D3963B", 8, 0, "8", null),
			// Acciones
			("Pérdida", "#B5523B", 5, 3, "p", null),
			("Recuperación", "#4E9E6A", 3, 5, "r", null),
			("Tiro", "#5B7FB8", 5, 2, "a", null),
			("Tiro a puerta", "#3F6FC4", 5, 3, "d", null),
			("Gol a favor", "#2E8B57", 10, 4, "g", null),
			("Gol en contra", "#9E3B3B", 10, 4, "g", "Shift_L"),
			("Tiro bloqueado", "#6F86A8", 5, 2, "a", "Shift_L"),
			("Tiro rival", "#8A5A6E", 5, 3, "d", "Shift_L"),
			("Tiro a puerta rival", "#A0466A", 5, 3, "b", null),
			("Parada", "#3C9AA0", 5, 3, "e", null),
			("Parada de tiro a puerta", "#2F8A90", 5, 3, "n", null),
			("Falta cometida", "#C0704A", 4, 3, "f", null),
			("Falta recibida", "#7FA04A", 4, 3, "f", "Shift_L"),
			// Otros
			("Corte extra", "#777777", 14, 0, "o", null),
			// Disciplina: la doble amarilla y la roja expulsan (2 minutos con uno menos)
			("Amarilla", "#E3C23A", 3, 3, "l", null),
			("Doble amarilla", "#E0892E", 3, 3, "l", "Shift_L"),
			("Roja", "#C0392B", 3, 3, "m", null),
			("Expulsión rival", "#8E3A5A", 3, 3, "m", "Shift_L"),
		};

		/// <summary>Grupos del panel de etiquetado, en orden, con sus categorías (las desconocidas van a «Otras»).</summary>
		public static readonly (string Title, string[] Names)[] Groups = {
			("Ataque", new [] { "Salida de presión", "Ataque posicional corto", "Ataque posicional largo", "Transición ofensiva", "5x4 corto", "5x4 largo", "3x4" }),
			("Defensa", new [] { "Defensa alta", "Defensa posicional corta", "Defensa posicional larga", "Transición defensiva", "4x5 corto", "4x5 largo", "4x3" }),
			("ABP ofensivas", new [] { "Banda corta", "Banda media", "Banda larga", "Córner", "Falta", "10 metros", "Penalti", "Saque de meta" }),
			("ABP defensivas", new [] { "Defensa banda", "Defensa córner", "Defensa falta" }),
			("Acciones", new [] { "Pérdida", "Recuperación", "Tiro", "Tiro a puerta", "Tiro bloqueado", "Gol a favor", "Gol en contra",
				"Tiro rival", "Tiro a puerta rival", "Parada", "Parada de tiro a puerta", "Falta cometida", "Falta recibida" }),
			("Disciplina", new [] { "Amarilla", "Doble amarilla", "Roja", "Expulsión rival" }),
		};

		/// <summary>Grupo de una categoría por su nombre, o null si no es de la plantilla.</summary>
		public static string GroupOf (string name) => Groups.FirstOrDefault (g => g.Names.Contains (name)).Title;

		/// <summary>Tarjetas y expulsiones (se añaden también a los partidos creados antes con esta plantilla).</summary>
		public static readonly string[] Discipline = { "Amarilla", "Doble amarilla", "Roja", "Expulsión rival" };

		/// <summary>
		/// Añade a un panel de la plantilla de fútbol sala las tarjetas que le falten (partidos creados antes de existir).
		/// Devuelve cuántas ha añadido. Solo toca paneles con el nombre de esta plantilla.
		/// </summary>
		public static int AddMissingDiscipline (Dashboard d)
		{
			if (d?.Name != NAME)
				return 0;
			var have = new HashSet<string> (d.List.OfType<AnalysisEventButton> ().Select (b => b.EventType.Name));
			var missing = Catalog ().Where (b => Discipline.Contains (b.EventType.Name) && !have.Contains (b.EventType.Name)).ToList ();
			double y = d.List.Count == 0 ? 10 : d.List.Max (b => b.Position.Y) + 90;
			for (int i = 0; i < missing.Count; i++) {
				missing [i].Position = new Point (10 + i * 130, y);
				d.List.Add (missing [i]);
			}
			return missing.Count;
		}

		/// <summary>Eventos que se marcan en el campo (zona): jugadas a balón parado, pérdidas, recuperaciones, tiros, goles, paradas y faltas.</summary>
		public static readonly HashSet<string> ZoneEvents = new HashSet<string> {
			"Defensa banda", "Defensa córner", "Defensa falta", "Banda corta", "Banda media", "Banda larga", "Córner", "Falta",
			"10 metros", "Penalti", "Saque de meta", "Pérdida", "Recuperación", "Tiro", "Tiro a puerta", "Gol a favor", "Gol en contra",
			"Tiro bloqueado", "Tiro rival", "Tiro a puerta rival", "Parada", "Parada de tiro a puerta", "Falta cometida", "Falta recibida"
		};

		/// <summary>Eventos predefinidos que se pueden añadir a una plantilla propia (copias nuevas, con su color, tecla y si van al campo).</summary>
		public static List<AnalysisEventButton> Catalog () => Create ().List.OfType<AnalysisEventButton> ().ToList ();

		public static Dashboard Create ()
		{
			var d = new Dashboard { Name = NAME, GamePeriods = new List<string> { "1", "2" } };
			for (int i = 0; i < categories.Length; i++) {
				var (name, color, before, after, key, mod) = categories [i];
				d.List.Add (new AnalysisEventButton {
					EventType = new AnalysisEventType { Name = name, Color = Color.Parse (color), SortMethod = SortMethodType.SortByStartTime,
						TagFieldPosition = ZoneEvents.Contains (name) },
					Start = new Time { TotalSeconds = before },
					Stop = new Time { TotalSeconds = after },
					HotKey = new HotKey { Key = (int)Keyboard.KeyvalFromName (key), Modifier = mod == null ? -1 : (int)Keyboard.KeyvalFromName (mod) },
					Position = new Point (10 + (i % 7) * 130, 10 + (i / 7) * 90),
					Width = 120,
					Height = 80,
				});
			}
			return d;
		}
	}
}
