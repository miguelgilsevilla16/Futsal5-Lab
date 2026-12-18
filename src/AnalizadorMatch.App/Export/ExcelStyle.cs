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
using ClosedXML.Excel;

namespace AnalizadorMatch.App.Export
{
	/// <summary>Estilo común de los libros exportados: cabecera oscura, filas alternas, bordes finos y totales con fórmulas.</summary>
	public static class ExcelStyle
	{
		public static readonly XLColor Header = XLColor.FromHtml ("#1E293B");
		public static readonly XLColor Band = XLColor.FromHtml ("#F8FAFC");
		public static readonly XLColor Line = XLColor.FromHtml ("#CBD5E1");
		public static readonly XLColor Good = XLColor.FromHtml ("#DCFCE7");
		public static readonly XLColor Bad = XLColor.FromHtml ("#FEE2E2");
		public static readonly XLColor BannerFill = XLColor.FromHtml ("#0F172A");
		public static readonly XLColor CardFill = XLColor.FromHtml ("#F1F5F9");

		/// <summary>Formato de duración: minutos que pueden pasar de 59, y segundos. Hay que guardar el valor como fracción de día.</summary>
		public const string Clock = "[mm]:ss";

		/// <summary>Duración en ms como valor de Excel (fracción de día) para que el formato <see cref="Clock"/> la muestre.</summary>
		public static double Days (long ms) => ms / 86400000.0;

		/// <summary>Escribe una tabla con cabecera y devuelve su rango. Las columnas (desde la 2.ª) van centradas.</summary>
		public static IXLRange Table (IXLWorksheet ws, int row, string[] head, IEnumerable<object[]> rows,
			IDictionary<int, string> formats = null, bool freeze = false, bool filter = true, int col0 = 1)
		{
			int last = col0 + head.Length - 1;
			for (int c = 0; c < head.Length; c++)
				ws.Cell (row, col0 + c).Value = head [c];
			var hr = ws.Range (row, col0, row, last);
			hr.Style.Font.Bold = true;
			hr.Style.Font.FontColor = XLColor.White;
			hr.Style.Fill.BackgroundColor = Header;
			hr.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

			int r = row + 1;
			foreach (var data in rows) {
				for (int c = 0; c < data.Length && c < head.Length; c++) {
					if (data [c] == null)
						continue;
					var cell = ws.Cell (r, col0 + c);
					cell.Value = XLCellValue.FromObject (data [c]);
					if (c > 0)
						cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
					if (formats != null && formats.TryGetValue (c, out var f))
						cell.Style.NumberFormat.Format = f;
				}
				if ((r - row) % 2 == 0)
					ws.Range (r, col0, r, last).Style.Fill.BackgroundColor = Band;
				r++;
			}

			var all = ws.Range (row, col0, Math.Max (row, r - 1), last);
			all.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
			all.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
			all.Style.Border.OutsideBorderColor = Line;
			all.Style.Border.InsideBorderColor = Line;
			if (filter)
				all.SetAutoFilter ();
			if (freeze)
				ws.SheetView.FreezeRows (row);
			return all;
		}

		/// <summary>Fila de totales con fórmulas =SUM() reales sobre las filas de datos.</summary>
		public static void SumRow (IXLWorksheet ws, int row, int firstData, int lastData, int cols, int[] sumCols, string label = "Total")
		{
			ws.Cell (row, 1).Value = label;
			var r = ws.Range (row, 1, row, cols);
			r.Style.Font.Bold = true;
			r.Style.Border.TopBorder = XLBorderStyleValues.Medium;
			r.Style.Border.TopBorderColor = Header;
			foreach (int c in sumCols) {
				var cell = ws.Cell (row, c);
				string col = cell.Address.ColumnLetter;
				cell.FormulaA1 = $"=SUM({col}{firstData}:{col}{lastData})";
				cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			}
		}

		/// <summary>Resaltado suave en columnas de balance: verde si es positivo, rojo si es negativo.</summary>
		public static void Balance (IXLRange range)
		{
			range.AddConditionalFormat ().WhenGreaterThan (0).Fill.SetBackgroundColor (Good);
			range.AddConditionalFormat ().WhenLessThan (0).Fill.SetBackgroundColor (Bad);
		}

		/// <summary>Banner oscuro de una fila combinada, con el texto en blanco.</summary>
		public static void Banner (IXLWorksheet ws, int row, int lastCol, string text, double size, bool bold = true)
		{
			var r = ws.Range (row, 1, row, lastCol);
			r.Merge ();
			r.Style.Fill.BackgroundColor = BannerFill;
			r.Style.Font.FontColor = XLColor.White;
			r.Style.Font.Bold = bold;
			r.Style.Font.FontSize = size;
			r.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
			r.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
			r.Style.Alignment.Indent = 1;
			ws.Cell (row, 1).Value = text;
			ws.Row (row).Height = size > 14 ? 40 : 24;
		}

		/// <summary>Tarjetas KPI: cada una ocupa dos columnas combinadas en tres filas (etiqueta, valor y detalle).</summary>
		public static void Cards (IXLWorksheet ws, int row, IList<(string Label, string Value, string Detail)> cards)
		{
			for (int i = 0; i < cards.Count; i++) {
				int c1 = i * 2 + 1, c2 = c1 + 1;
				var box = ws.Range (row, c1, row + 2, c2);
				box.Style.Fill.BackgroundColor = CardFill;
				box.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
				box.Style.Border.OutsideBorderColor = Line;
				CardLine (ws, row, c1, c2, cards [i].Label, 9, true, "#64748B");
				CardLine (ws, row + 1, c1, c2, cards [i].Value, 20, true, "#0F172A");
				CardLine (ws, row + 2, c1, c2, cards [i].Detail, 10, false, "#475569");
			}
			ws.Row (row + 1).Height = 36;
		}

		static void CardLine (IXLWorksheet ws, int row, int c1, int c2, string text, double size, bool bold, string color)
		{
			var r = ws.Range (row, c1, row, c2);
			r.Merge ();
			ws.Cell (row, c1).Value = text;
			r.Style.Font.FontSize = size;
			r.Style.Font.Bold = bold;
			r.Style.Font.FontColor = XLColor.FromHtml (color);
			r.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			r.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
		}

		/// <summary>Texto explicativo: fila combinada con ajuste de línea y fondo suave.</summary>
		public static void Note (IXLWorksheet ws, int row, int col0, int lastCol, string text, double height = 30)
		{
			var r = ws.Range (row, col0, row, lastCol);
			r.Merge ();
			r.Style.Fill.BackgroundColor = CardFill;
			r.Style.Font.FontSize = 10;
			r.Style.Font.FontColor = XLColor.FromHtml ("#334155");
			r.Style.Alignment.WrapText = true;
			r.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
			ws.Cell (row, col0).Value = text;
			ws.Row (row).Height = height;
		}

		/// <summary>Ajusta el ancho a su contenido con un margen cómodo.</summary>
		public static void Fit (IXLWorksheet ws)
		{
			ws.Columns ().AdjustToContents ();
			foreach (var col in ws.ColumnsUsed ())
				col.Width += 2;
		}
	}
}
