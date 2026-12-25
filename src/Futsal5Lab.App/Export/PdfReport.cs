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
using System.IO;
using System.Linq;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace Futsal5Lab.App.Export
{
	/// <summary>Categoría del informe: nombre, color, eventos, porcentaje y tiempos ya formateados.</summary>
	public record PdfCategory (string Name, string Color, int Count, string Share, string Total, string Average);

	/// <summary>Fila de una parte del partido.</summary>
	public record PdfPeriod (string Name, int Events, string Goals, int Shots, int FoulsCommitted, int FoulsReceived);

	/// <summary>Fila de jugador con la valoración PIR (pesos de partida) y sus derivados.</summary>
	public record PdfPlayer (string Label, string Minutes, int Events, int Shots, int OnTarget, int Goals, int Losses, int Recoveries,
		int FoulsCommitted, int FoulsReceived, int Saves, int Plus, double Pir, double? Per20, int Yellow = 0, int Red = 0)
	{
		public int Balance => Recoveries - Losses;
		public string Accuracy => Shots == 0 ? "—" : (100.0 * OnTarget / Shots).ToString ("0", CultureInfo.InvariantCulture) + " %";
	}

	/// <summary>Quinteto del equipo local con su índice de dominio y rendimiento por 20 minutos.</summary>
	public record PdfFive (string Label, string Minutes, int For, int Against, double Dom, double? Rend);

	/// <summary>Evento del registro por minuto.</summary>
	public record PdfEvent (string Minute, string Period, string Group, string Category, string Color, string Players, string Zone, string Video);

	/// <summary>Todo lo que lleva el informe del partido, ya calculado (las mismas cifras que el Excel).</summary>
	public class PdfMatchReport
	{
		public string Title, Subtitle;
		public List<(string Label, string Value, string Detail)> Cards = new ();
		public List<(string Concept, double? Ours, double? Theirs)> Team = new ();
		public List<(string Label, string Who, string Value)> QuickRead = new ();
		public List<PdfCategory> Categories = new ();
		public List<PdfPeriod> Periods = new ();
		public List<PdfPlayer> Players = new ();
		public List<PdfFive> Fives = new ();
		public List<(string Title, byte[] Png)> Maps = new ();
		/// <summary>Todos los eventos en orden de partido.</summary>
		public List<PdfEvent> Events = new ();
		public byte[] CompareChart, CategoriesChart, MinutesChart;
	}

	/// <summary>
	/// Informe PDF del partido (PDFsharp/MigraDoc, MIT), con la misma estructura y colores que el Excel: resumen con tarjetas,
	/// comparativa y lectura rápida; jugadores con valoración; quintetos; minutos y mapas del campo. Se renderiza con las
	/// fuentes instaladas en Windows (no se redistribuye ninguna fuente).
	/// </summary>
	public static class PdfReport
	{
		// La build Core de PDFsharp 6.2 no busca fuentes del sistema si no se pide: sin esto el render falla
		// ("Courier New cannot be resolved"). Solo tiene efecto en Windows, que es la plataforma de la app.
		static PdfReport () => PdfSharp.Fonts.GlobalFontSettings.UseWindowsFontsUnderWindows = true;

		// Mismos colores que ExcelStyle
		static readonly Color INK = Hex ("#0F172A"), HEAD = Hex ("#1E293B"), BAND = Hex ("#F8FAFC"), LINE = Hex ("#CBD5E1"),
			CARD = Hex ("#F1F5F9"), MUTED = Hex ("#64748B"), GOOD = Hex ("#DCFCE7"), BAD = Hex ("#FEE2E2"), SUB = Hex ("#CBD5E1");

		const double CONTENT_CM = 18.0; // A4 vertical con márgenes de 1,5 cm

		public static Document Build (PdfMatchReport r)
		{
			var doc = new Document { Info = { Title = r.Title, Subject = "Informe de análisis" } };
			var normal = doc.Styles [StyleNames.Normal];
			normal.Font.Name = "Arial";
			normal.Font.Size = 9;
			normal.Font.Color = INK;
			var h = doc.Styles.AddStyle ("Section", StyleNames.Normal);
			h.Font.Size = 12;
			h.Font.Bold = true;
			h.ParagraphFormat.SpaceBefore = Unit.FromCentimeter (0.5);
			h.ParagraphFormat.SpaceAfter = Unit.FromCentimeter (0.2);
			h.ParagraphFormat.KeepWithNext = true;

			var sec = doc.AddSection ();
			Page (sec);
			Banner (sec, r.Title, r.Subtitle);
			Cards (sec, r.Cards);

			sec.AddParagraph ("Nuestro equipo frente al rival", "Section");
			var two = Columns (sec, 8.0, 10.0);
			TeamTable (two.Cells [0], r.Team);
			if (r.CompareChart != null)
				Image (two.Cells [1], r.CompareChart, 9.6);

			if (r.QuickRead.Count > 0) {
				sec.AddParagraph ("Lectura rápida del partido", "Section");
				var t = Table (sec, new[] { "Indicador", "Jugador / quinteto", "Valor" }, new[] { 8.0, 7.0, 3.0 });
				foreach (var (label, who, value) in r.QuickRead)
					Row (t, Right (2), label, who, value).Cells [1].Format.Font.Bold = true;
			}

			sec.AddParagraph ("Categorías", "Section");
			var cat = Columns (sec, 8.6, 9.4);
			var ct = Table (cat.Cells [0], new[] { "", "Categoría", "Ev.", "%", "Total", "Media" }, new[] { 0.4, 3.4, 0.9, 1.3, 1.3, 1.3 });
			foreach (var c in r.Categories) {
				var row = Row (ct, Right (2, 3, 4, 5), "", c.Name, c.Count.ToString (), c.Share, c.Total, c.Average);
				row.Cells [0].Shading.Color = Hex (c.Color);
			}
			if (r.Categories.Count > 0)
				TotalRow (ct, Right (2), "", "Total", r.Categories.Sum (c => c.Count).ToString (), "", "", "");
			if (r.CategoriesChart != null)
				Image (cat.Cells [1], r.CategoriesChart, 9.2);

			if (r.Periods.Count > 0) {
				sec.AddParagraph ("Por parte", "Section");
				var pt = Table (sec, new[] { "Parte", "Eventos", "Goles", "Tiros", "Faltas cometidas", "Faltas recibidas" }, new[] { 4.0, 2.6, 2.6, 2.6, 3.1, 3.1 });
				foreach (var p in r.Periods)
					Row (pt, Right (1, 2, 3, 4, 5), p.Name, p.Events.ToString (), p.Goals, p.Shots.ToString (), p.FoulsCommitted.ToString (), p.FoulsReceived.ToString ());
			}

			// Jugadores y quintetos en horizontal: muchas columnas
			if (r.Players.Count > 0 || r.Fives.Count > 0) {
				var wide = doc.AddSection ();
				Page (wide, landscape: true);
				if (r.Players.Count > 0) {
					wide.AddParagraph ("Jugadores", "Section").Format.SpaceBefore = 0;
					var heads = new[] { "Jugador", "Min.", "Ev.", "Tiros", "A puerta", "Goles", "Pérd.", "Recup.", "F. com.", "F. rec.", "Par.", "Amar.", "Rojas", "Balance", "Puntería", "+/−", "PIR", "Val./20" };
					var widths = new[] { 4.2, 1.4, 1.1, 1.2, 1.5, 1.2, 1.3, 1.4, 1.4, 1.3, 1.1, 1.1, 1.1, 1.6, 1.6, 1.2, 1.3, 1.6 };
					var jt = Table (wide, heads, widths);
					foreach (var p in r.Players) {
						var row = Row (jt, Right (Enumerable.Range (1, 17).ToArray ()), p.Label, p.Minutes, p.Events.ToString (), p.Shots.ToString (),
							p.OnTarget.ToString (), p.Goals.ToString (), p.Losses.ToString (), p.Recoveries.ToString (), p.FoulsCommitted.ToString (),
							p.FoulsReceived.ToString (), p.Saves.ToString (), p.Yellow.ToString (), p.Red.ToString (), Signed (p.Balance), p.Accuracy, Signed (p.Plus), Num (p.Pir), p.Per20 is double v ? Num (v) : "—");
						Balance (row.Cells [13], p.Balance);
						Balance (row.Cells [15], p.Plus);
						Balance (row.Cells [16], p.Pir);
						row.Cells [16].Format.Font.Bold = true;
					}
					Note (wide, "Balance: recuperaciones menos pérdidas. Puntería: tiros a puerta sobre el total de tiros (un gol cuenta como tiro a puerta). Rojas: doble amarilla o roja directa. +/−: goles a favor menos en contra con el jugador en pista. "
						+ "PIR: valoración global con los pesos de partida (gol +4, parada +2, recuperación +1,5, tiro a puerta +1, falta recibida +0,5, tiro fuera −0,5, falta cometida −1, pérdida −2, amarilla −1, roja o doble amarilla −3). "
						+ "Val./20: PIR llevada a 20 minutos (con al menos 3 minutos jugados). En el Excel los pesos son editables.");
				}
				if (r.Fives.Count > 0) {
					wide.AddParagraph ("Quintetos del equipo local", "Section");
					var qt = Table (wide, new[] { "Quinteto (dorsales)", "Minutos", "Goles a favor", "Goles en contra", "+/−", "Índice de dominio", "Rendimiento / 20 min" },
						new[] { 6.0, 2.4, 2.8, 2.8, 2.0, 3.4, 3.6 });
					foreach (var f in r.Fives) {
						var row = Row (qt, Right (1, 2, 3, 4, 5, 6), f.Label, f.Minutes, f.For.ToString (), f.Against.ToString (), Signed (f.For - f.Against),
							Signed (f.Dom), f.Rend is double v ? Num (v) : "—");
						Balance (row.Cells [4], f.For - f.Against);
						Balance (row.Cells [5], f.Dom);
						if (f.Rend is double rv)
							Balance (row.Cells [6], rv);
					}
					Note (wide, "Índice de dominio: tiros a favor menos en contra, más recuperaciones menos pérdidas, más faltas recibidas menos cometidas. "
						+ "Rendimiento / 20 min: (goles a favor − en contra) × 4 más el dominio, llevado a 20 minutos; solo con al menos 2 minutos juntos.");
				}
				if (r.MinutesChart != null) {
					wide.AddParagraph ("Minutos jugados", "Section");
					Image (wide, r.MinutesChart, 13);
				}
			}

			if (r.Maps.Count > 0) {
				var maps = doc.AddSection ();
				Page (maps);
				maps.AddParagraph ("Mapas del campo", "Section").Format.SpaceBefore = 0;
				Note (maps, "Pista de 40×20 m. Cada punto es un evento con posición y su color es el de la categoría. El equipo local ataca siempre hacia la derecha.");
				foreach (var (title, png) in r.Maps) {
					var p = maps.AddParagraph (title);
					p.Format.Font.Bold = true;
					p.Format.SpaceBefore = Unit.FromCentimeter (0.3);
					p.Format.KeepWithNext = true;
					Image (maps, png, 16);
				}
			}
			if (r.Events.Count > 0)
				EventLog (doc, r.Events);
			return doc;
		}

		/// <summary>Registro de eventos: primero separados por bloques (ataque, defensa, ABP…) y después todos por orden.</summary>
		static void EventLog (Document doc, List<PdfEvent> events)
		{
			var sec = doc.AddSection ();
			Page (sec);
			sec.AddParagraph ("Registro de eventos por bloques", "Section").Format.SpaceBefore = 0;
			Note (sec, "Cuándo ocurrió cada cosa: minuto de partido (vacío si no hay crono) y tiempo en el vídeo para ir a la jugada.");
			var order = Futsal5Lab.App.Templates.FutsalTemplate.Groups.Select (g => g.Title).ToList ();
			foreach (var g in events.GroupBy (e => e.Group).OrderBy (g => order.IndexOf (g.Key) < 0 ? int.MaxValue : order.IndexOf (g.Key)).ThenBy (g => g.Key)) {
				var title = sec.AddParagraph (g.Key + " (" + g.Count () + ")");
				title.Format.Font.Bold = true;
				title.Format.SpaceBefore = Unit.FromCentimeter (0.35);
				title.Format.SpaceAfter = Unit.FromCentimeter (0.1);
				title.Format.KeepWithNext = true;
				var t = Table (sec, new[] { "", "Minuto", "Parte", "Evento", "Jugadores", "Zona", "Vídeo" }, new[] { 0.4, 1.4, 1.6, 4.0, 6.0, 3.2, 1.4 });
				foreach (var e in g)
					Row (t, Right (1, 6), "", e.Minute, e.Period, e.Category, e.Players, e.Zone, e.Video).Cells [0].Shading.Color = Hex (e.Color);
			}

			var all = doc.AddSection ();
			Page (all);
			all.AddParagraph ("Todos los eventos por orden", "Section").Format.SpaceBefore = 0;
			var at = Table (all, new[] { "", "Minuto", "Parte", "Bloque", "Evento", "Jugadores", "Vídeo" }, new[] { 0.4, 1.4, 1.6, 2.6, 3.8, 6.8, 1.4 });
			foreach (var e in events)
				Row (at, Right (1, 6), "", e.Minute, e.Period, e.Group, e.Category, e.Players, e.Video).Cells [0].Shading.Color = Hex (e.Color);
		}

		/// <summary>Renderiza el documento a PDF en el flujo indicado (no lo cierra).</summary>
		public static void Render (Document doc, Stream output)
		{
			var renderer = new PdfDocumentRenderer { Document = doc };
			renderer.RenderDocument ();
			renderer.PdfDocument.Save (output, false);
		}

		static void Page (Section sec, bool landscape = false)
		{
			var ps = sec.PageSetup;
			ps.PageFormat = PageFormat.A4;
			ps.Orientation = landscape ? Orientation.Landscape : Orientation.Portrait;
			ps.TopMargin = ps.BottomMargin = Unit.FromCentimeter (1.5);
			ps.LeftMargin = ps.RightMargin = Unit.FromCentimeter (1.5);
			var foot = sec.Footers.Primary.AddParagraph ();
			foot.Format.Font.Size = 7;
			foot.Format.Font.Color = MUTED;
			foot.Format.Alignment = ParagraphAlignment.Right;
			foot.AddText ("Futsal5 Lab · página ");
			foot.AddPageField ();
			foot.AddText (" de ");
			foot.AddNumPagesField ();
		}

		static void Banner (Section sec, string title, string subtitle)
		{
			var t = sec.AddTable ();
			t.AddColumn (Unit.FromCentimeter (CONTENT_CM));
			var c = t.AddRow ().Cells [0];
			c.Shading.Color = INK;
			c.Format.LeftIndent = c.Format.RightIndent = Unit.FromCentimeter (0.3);
			var p = c.AddParagraph (title ?? "");
			p.Format.Font.Size = 18;
			p.Format.Font.Bold = true;
			p.Format.Font.Color = Colors.White;
			p.Format.SpaceBefore = Unit.FromCentimeter (0.25);
			var s = c.AddParagraph (subtitle ?? "");
			s.Format.Font.Size = 9;
			s.Format.Font.Color = SUB;
			s.Format.SpaceAfter = Unit.FromCentimeter (0.25);
			sec.AddParagraph ().Format.SpaceAfter = Unit.FromCentimeter (0.2);
		}

		static void Cards (Section sec, List<(string Label, string Value, string Detail)> cards)
		{
			if (cards.Count == 0)
				return;
			var t = sec.AddTable ();
			double w = CONTENT_CM / cards.Count;
			foreach (var _ in cards)
				t.AddColumn (Unit.FromCentimeter (w));
			var row = t.AddRow ();
			for (int i = 0; i < cards.Count; i++) {
				var c = row.Cells [i];
				c.Shading.Color = CARD;
				c.Borders.Left.Width = c.Borders.Right.Width = 2;
				c.Borders.Left.Color = c.Borders.Right.Color = Colors.White;
				c.Format.LeftIndent = Unit.FromCentimeter (0.15);
				var l = c.AddParagraph (cards [i].Label);
				l.Format.Font.Size = 6.5;
				l.Format.Font.Color = MUTED;
				l.Format.SpaceBefore = Unit.FromCentimeter (0.15);
				var v = c.AddParagraph (cards [i].Value);
				v.Format.Font.Size = 16;
				v.Format.Font.Bold = true;
				var d = c.AddParagraph (cards [i].Detail);
				d.Format.Font.Size = 7;
				d.Format.Font.Color = MUTED;
				d.Format.SpaceAfter = Unit.FromCentimeter (0.15);
			}
		}

		static void TeamTable (Cell host, List<(string Concept, double? Ours, double? Theirs)> rows)
		{
			var t = Table (host, new[] { "Concepto", "Nuestro equipo", "Rival" }, new[] { 4.2, 1.9, 1.5 });
			foreach (var (concept, ours, theirs) in rows) {
				var row = Row (t, Right (1, 2), concept, ours is double a ? Num (a) : "", theirs is double b ? Num (b) : "");
				if (ours == null && theirs == null) {
					row.Format.Font.Italic = true;
					row.Format.Font.Color = MUTED;
				}
			}
		}

		/// <summary>Fila de dos columnas sin bordes para poner una tabla y un gráfico lado a lado.</summary>
		static Row Columns (Section sec, double left, double right)
		{
			var t = sec.AddTable ();
			t.AddColumn (Unit.FromCentimeter (left));
			t.AddColumn (Unit.FromCentimeter (right));
			var row = t.AddRow ();
			row.VerticalAlignment = VerticalAlignment.Top;
			row.Cells [1].Format.Alignment = ParagraphAlignment.Right;
			return row;
		}

		static Table Table (Section sec, string[] heads, double[] widthsCm) => Style (sec.AddTable (), heads, widthsCm);

		static Table Table (Cell host, string[] heads, double[] widthsCm) => Style (host.Elements.AddTable (), heads, widthsCm);

		static Table Style (Table t, string[] heads, double[] widthsCm)
		{
			t.Borders.Width = 0.4;
			t.Borders.Color = LINE;
			t.Format.Font.Size = 8;
			t.TopPadding = t.BottomPadding = Unit.FromPoint (1.5);
			t.LeftPadding = t.RightPadding = Unit.FromPoint (3);
			foreach (var w in widthsCm)
				t.AddColumn (Unit.FromCentimeter (w));
			var head = t.AddRow ();
			head.HeadingFormat = true;
			head.Shading.Color = HEAD;
			head.Format.Font.Bold = true;
			head.Format.Font.Color = Colors.White;
			for (int i = 0; i < heads.Length; i++)
				head.Cells [i].AddParagraph (heads [i]);
			return t;
		}

		static HashSet<int> Right (params int[] cols) => new HashSet<int> (cols);

		static Row Row (Table t, HashSet<int> right, params string[] cells)
		{
			var row = t.AddRow ();
			if (t.Rows.Count % 2 == 1)
				row.Shading.Color = BAND;
			for (int i = 0; i < cells.Length; i++) {
				row.Cells [i].AddParagraph (cells [i] ?? "");
				if (right.Contains (i))
					row.Cells [i].Format.Alignment = ParagraphAlignment.Right;
			}
			return row;
		}

		static void TotalRow (Table t, HashSet<int> right, params string[] cells)
		{
			var row = Row (t, right, cells);
			row.Shading.Color = CARD;
			row.Format.Font.Bold = true;
		}

		static void Balance (Cell c, double v)
		{
			if (v > 0)
				c.Shading.Color = GOOD;
			else if (v < 0)
				c.Shading.Color = BAD;
		}

		static void Note (Section sec, string text)
		{
			var p = sec.AddParagraph (text);
			p.Format.Font.Size = 7;
			p.Format.Font.Color = MUTED;
			p.Format.SpaceBefore = Unit.FromCentimeter (0.15);
		}

		static void Image (Section sec, byte[] png, double widthCm) => Size (sec.AddImage (Base64 (png)), widthCm);

		static void Image (Cell c, byte[] png, double widthCm) => Size (c.AddImage (Base64 (png)), widthCm);

		static void Size (MigraDoc.DocumentObjectModel.Shapes.Image img, double widthCm)
		{
			img.LockAspectRatio = true;
			img.Width = Unit.FromCentimeter (widthCm);
		}

		// MigraDoc lee imágenes en memoria con el prefijo «base64:»
		static string Base64 (byte[] png) => "base64:" + Convert.ToBase64String (png);

		static string Num (double v) => v.ToString (v == Math.Floor (v) ? "0" : "0.0", CultureInfo.GetCultureInfo ("es-ES"));

		static string Signed (double v) => v > 0 ? "+" + Num (v) : Num (v);

		static Color Hex (string hex)
		{
			hex = (hex ?? "").TrimStart ('#');
			if (hex.Length != 6 || !uint.TryParse (hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
				return Colors.Gray;
			return new Color (0xFF000000 | v);
		}
	}
}
