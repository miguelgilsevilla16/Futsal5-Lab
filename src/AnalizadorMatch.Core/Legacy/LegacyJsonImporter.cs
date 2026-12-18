using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;

namespace AnalizadorMatch.Domain.Models
{
	public enum ButtonKind
	{
		Analysis,
		Timer,
		Score,
		Penalty,
		Player
	}

	public class LegacyButton
	{
		public string Name { get; set; }
		public ButtonKind Kind { get; set; }
		public int LeadMs { get; set; }
		public int LagMs { get; set; }
	}

	public class LegacyBoard
	{
		public string Name { get; set; }
		public List<LegacyButton> Buttons { get; set; } = new List<LegacyButton>();
	}

	public class LegacyTeam
	{
		public string Name { get; set; }
		public List<Player> Players { get; set; } = new List<Player>();
	}
}

namespace AnalizadorMatch.Domain.Legacy
{
	using AnalizadorMatch.Domain.Models;

	/// <summary>
	/// Importador opcional e aislado para leer plantillas (.lct/.ltt) o proyectos (.lgm) heredados
	/// sin acoplar el resto de la aplicación a los tipos de LongoMatch.
	/// </summary>
	public static class LegacyJsonImporter
	{
		public static LegacyBoard ImportBoard(string path)
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
				return null;

			var dashboard = Serializer.Load<Dashboard>(path);
			if (dashboard == null)
				return null;

			var board = new LegacyBoard
			{
				Name = dashboard.Name ?? Path.GetFileNameWithoutExtension(path)
			};

			if (dashboard.List != null)
			{
				foreach (var btn in dashboard.List)
				{
					int leadMs = 0, lagMs = 0;
					if (btn is TimedDashboardButton timed)
					{
						leadMs = timed.Start != null ? timed.Start.MSeconds : 0;
						lagMs = timed.Stop != null ? timed.Stop.MSeconds : 0;
					}

					board.Buttons.Add(new LegacyButton
					{
						Name = btn.Name ?? "",
						Kind = ButtonKind.Analysis,
						LeadMs = leadMs,
						LagMs = lagMs
					});
				}
			}

			return board;
		}

		public static LegacyTeam ImportTeam(string path)
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
				return null;

			var team = Serializer.Load<Team>(path);
			if (team == null)
				return null;

			return new LegacyTeam
			{
				Name = team.TeamName ?? Path.GetFileNameWithoutExtension(path),
				Players = team.List ?? new List<Player>()
			};
		}

		public static Project ImportProject(string path)
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
				return null;

			return Serializer.Load<Project>(path);
		}
	}

	/// <summary>
	/// Importador opcional e aislado para formatos heredados (.lct, .ltt, .lgm).
	/// </summary>
	public static class LegacyImporter
	{
		public static LegacyBoard ImportBoard(string path) => LegacyJsonImporter.ImportBoard(path);
		public static LegacyTeam ImportTeam(string path) => LegacyJsonImporter.ImportTeam(path);
		public static Project ImportProject(string path) => LegacyJsonImporter.ImportProject(path);
	}
}
