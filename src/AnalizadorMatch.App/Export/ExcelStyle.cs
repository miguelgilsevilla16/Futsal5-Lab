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

		/// <summary>Formato de duración: minutos que pueden pasar de 59, y segundos. Hay que guardar el valor como fracción de día.</summary>
		public const string Clock = "[mm]:ss";

		/// <summary>Duración en ms como valor de Excel (fracción de día) para que el formato <see cref="Clock"/> la muestre.</summary>
		public static double Days (long ms) => ms / 86400000.0;

		/// <summary>Escribe una tabla con cabecera y devuelve su rango. Las columnas (desde la 2.ª) van centradas.</summary>
		public static IXLRange Table (IXLWorksheet ws, int row, string[] head, IEnumerable<object[]> rows,
			IDictionary<int, string> formats = null, bool freeze = false, bool filter = true)
		{
			for (int c = 0; c < head.Length; c++)
				ws.Cell (row, c + 1).Value = head [c];
			var hr = ws.Range (row, 1, row, head.Length);
			hr.Style.Font.Bold = true;
			hr.Style.Font.FontColor = XLColor.White;
			hr.Style.Fill.BackgroundColor = Header;
			hr.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

			int r = row + 1;
			foreach (var data in rows) {
				for (int c = 0; c < data.Length && c < head.Length; c++) {
					if (data [c] == null)
						continue;
					var cell = ws.Cell (r, c + 1);
					cell.Value = XLCellValue.FromObject (data [c]);
					if (c > 0)
						cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
					if (formats != null && formats.TryGetValue (c, out var f))
						cell.Style.NumberFormat.Format = f;
				}
				if ((r - row) % 2 == 0)
					ws.Range (r, 1, r, head.Length).Style.Fill.BackgroundColor = Band;
				r++;
			}

			var all = ws.Range (row, 1, Math.Max (row, r - 1), head.Length);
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

		/// <summary>Ajusta el ancho a su contenido con un margen cómodo.</summary>
		public static void Fit (IXLWorksheet ws)
		{
			ws.Columns ().AdjustToContents ();
			foreach (var col in ws.ColumnsUsed ())
				col.Width += 2;
		}
	}
}
