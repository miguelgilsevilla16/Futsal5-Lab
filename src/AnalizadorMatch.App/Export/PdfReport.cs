//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

using StatRow = AnalizadorMatch.App.ViewModels.StatRow;
using PlayerStatRow = AnalizadorMatch.App.ViewModels.PlayerStatRow;

namespace AnalizadorMatch.App.Export
{
	/// <summary>
	/// Informe PDF del partido (PDFsharp/MigraDoc, MIT). Primero se construye el documento (sin fuentes del sistema) y después
	/// se renderiza con las fuentes instaladas en Windows (no se redistribuye ninguna fuente).
	/// </summary>
	public static class PdfReport
	{
		// La build Core de PDFsharp 6.2 no busca fuentes del sistema si no se pide: sin esto el render falla
		// ("Courier New cannot be resolved"). Solo tiene efecto en Windows, que es la plataforma de la app.
		static PdfReport () => PdfSharp.Fonts.GlobalFontSettings.UseWindowsFontsUnderWindows = true;

		public static Document Build (string title, string summary, IEnumerable<StatRow> categories, IEnumerable<PlayerStatRow> players)
		{
			var doc = new Document { Info = { Title = title, Subject = "Informe de análisis" } };
			var normal = doc.Styles ["Normal"];
			normal.Font.Name = "Arial";
			normal.Font.Size = 10;

			var sec = doc.AddSection ();
			sec.AddParagraph (title).Format.Font.Size = 18;
			sec.AddParagraph (summary ?? "").Format.SpaceAfter = 12;

			var cats = categories?.Where (c => c.Count > 0).ToList () ?? new List<StatRow> ();
			sec.AddParagraph ("Categorías").Format.Font.Size = 13;
			var t = Table (sec, 8.0, 3.0, 5.0);
			Header (t, "Categoría", "Eventos", "Tiempo total");
			foreach (var c in cats)
				Row (t, c.Name, c.Count.ToString (), c.Total);

			var list = players?.ToList () ?? new List<PlayerStatRow> ();
			if (list.Count > 0) {
				sec.AddParagraph ("Jugadores").Format.Font.Size = 13;
				var p = Table (sec, 4.0, 1.4, 1.4, 1.4, 1.4, 1.4, 1.4, 1.4, 1.4);
				Header (p, "Jugador", "Ev.", "Tiros", "A puerta", "Goles", "Pérd.", "Recup.", "F. com.", "F. rec.");
				foreach (var j in list)
					Row (p, j.Label, j.Events.ToString (), j.Shots.ToString (), j.OnTarget.ToString (), j.Goals.ToString (),
						j.Losses.ToString (), j.Recoveries.ToString (), j.FoulsCommitted.ToString (), j.FoulsReceived.ToString ());
			}
			return doc;
		}

		/// <summary>Renderiza el documento a PDF en el flujo indicado (no lo cierra).</summary>
		public static void Render (Document doc, Stream output)
		{
			var renderer = new PdfDocumentRenderer { Document = doc };
			renderer.RenderDocument ();
			renderer.PdfDocument.Save (output, false);
		}

		static Table Table (Section sec, params double [] widthsCm)
		{
			var t = sec.AddTable ();
			t.Borders.Width = 0.5;
			foreach (var w in widthsCm)
				t.AddColumn (Unit.FromCentimeter (w));
			return t;
		}

		static void Header (Table t, params string [] cells)
		{
			var row = t.AddRow ();
			row.HeadingFormat = true;
			row.Format.Font.Bold = true;
			row.Shading.Color = Colors.LightGray;
			for (int i = 0; i < cells.Length; i++)
				Fill (row.Cells [i], cells [i], i);
		}

		static void Row (Table t, params string [] cells)
		{
			var row = t.AddRow ();
			for (int i = 0; i < cells.Length; i++)
				Fill (row.Cells [i], cells [i], i);
		}

		// Primera columna a la izquierda (nombres); el resto, numéricas a la derecha
		static void Fill (Cell cell, string text, int column)
		{
			cell.AddParagraph (text);
			cell.Format.Alignment = column == 0 ? ParagraphAlignment.Left : ParagraphAlignment.Right;
		}
	}
}
