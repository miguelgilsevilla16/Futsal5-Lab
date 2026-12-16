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
using System.IO;
using System.Linq;
using AnalizadorMatch.App.Export;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;
using NUnit.Framework;
using SkiaSharp;

namespace Tests.App
{
	[TestFixture]
	public class TestExcelLayout
	{
		static readonly byte[] PNG_SIGNATURE = { 0x89, 0x50, 0x4E, 0x47 };

		[Test]
		public void MapWithoutPointsIsAPitchImage ()
		{
			byte[] png = PitchMapRenderer.Render ("Prueba", new MapDot[0], new MapLegend[0], "0 eventos");
			Assert.That (png.Take (4).ToArray (), Is.EqualTo (PNG_SIGNATURE));
			using var bmp = SKBitmap.Decode (png);
			Assert.That (bmp.Width, Is.EqualTo (PitchMapRenderer.WIDTH));
			Assert.That (bmp.Height, Is.EqualTo (PitchMapRenderer.HEIGHT));
		}

		[Test]
		public void EventDotTakesItsCategoryColour ()
		{
			// Punto en el centro de la pista con el color de la categoría: su píxel central es ese color
			byte[] png = PitchMapRenderer.Render ("Prueba", new[] { new MapDot (0.5, 0.5, "#FF0000") },
				new[] { new MapLegend ("Tiro a puerta", "#FF0000", 1) }, "1 evento");
			using var bmp = SKBitmap.Decode (png);
			var center = bmp.GetPixel (bmp.Width / 2 - 1, 100 + 520 / 2);
			Assert.That (center.Red, Is.GreaterThan (200));
			Assert.That (center.Green, Is.LessThan (60));
			Assert.That (center.Blue, Is.LessThan (60));
		}

		[Test]
		public void BarChartsHaveFixedWidthAndOneRowPerBar ()
		{
			byte[] png = ChartRenderer.Bars ("Distribución", new[] { new ChartBar ("Tiro", 3, "#1E293B"), new ChartBar ("Falta", 1, "#C2410C") });
			using var bmp = SKBitmap.Decode (png);
			Assert.That (bmp.Width, Is.EqualTo (ChartRenderer.WIDTH));
			Assert.That (bmp.Height, Is.EqualTo (64 + 2 * 36 + 24));
		}

		[Test]
		public void ComparisonChartDrawsOursAndTheirs ()
		{
			byte[] png = ChartRenderer.Compare ("Equipo", new[] { "Tiros", "Pérdidas" }, new double?[] { 4, 2 }, new double?[] { 3, null }, "Local", "Visitante");
			Assert.That (png.Take (4).ToArray (), Is.EqualTo (PNG_SIGNATURE));
			using var bmp = SKBitmap.Decode (png);
			Assert.That (bmp.Width, Is.EqualTo (ChartRenderer.WIDTH));
		}

		[Test]
		public void SummaryHasBannerAndKpiCards ()
		{
			var p = new Project {
				Description = new ProjectDescription { LocalName = "Local", VisitorName = "Visitante", Competition = "Liga" },
				Periods = new List<Period> (), Timers = new List<Timer> (), Timeline = new List<TimelineEvent> (),
				LocalTeamTemplate = new Team (), VisitorTeamTemplate = new Team ()
			};
			var st = new StatisticsViewModel (p, new List<TagButtonViewModel> ());
			using var ms = new MemoryStream ();
			st.SaveExcel (ms);
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			var rs = wb.Worksheet ("Resumen y Equipo");
			Assert.That (rs.Cell (1, 1).GetString (), Is.EqualTo ("Local – Visitante"));
			Assert.That (rs.Cell (1, 1).Style.Font.Bold, Is.True, "banner en negrita");
			Assert.That (rs.Cell (4, 1).GetString (), Is.EqualTo ("GOLES · LOCAL – VISITANTE"));
			Assert.That (rs.Cell (5, 3).GetString (), Is.EqualTo ("0 · 0"), "tiros · a puerta");
			Assert.That (rs.MergedRanges.Count (), Is.GreaterThan (5), "banner y tarjetas combinadas");
			Assert.That (rs.Pictures.Count (), Is.EqualTo (1), "con partido vacío solo la comparativa (sin categorías activas)");
		}

		[Test]
		public void EverySheetHidesGridLines ()
		{
			var p = new Project {
				Description = new ProjectDescription (), Periods = new List<Period> (), Timers = new List<Timer> (),
				Timeline = new List<TimelineEvent> (), LocalTeamTemplate = new Team (), VisitorTeamTemplate = new Team ()
			};
			var st = new StatisticsViewModel (p, new List<TagButtonViewModel> ());
			using var ms = new MemoryStream ();
			st.SaveExcel (ms);
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			Assert.That (wb.Worksheets.All (w => !w.ShowGridLines), Is.True);
		}

		[Test]
		public void EmptyMatchStillExportsSixTabsWithThreePitches ()
		{
			var p = new Project {
				Description = new ProjectDescription (), Periods = new List<Period> (), Timers = new List<Timer> (),
				Timeline = new List<TimelineEvent> (), LocalTeamTemplate = new Team (), VisitorTeamTemplate = new Team ()
			};
			var st = new StatisticsViewModel (p, new List<TagButtonViewModel> ());
			using var ms = new MemoryStream ();
			st.SaveExcel (ms);
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			Assert.That (wb.Worksheets.Select (w => w.Name), Is.EqualTo (new[] { "Resumen y Equipo", "Jugadores", "Quintetos", "Minutos", "Línea Temporal", "Mapas de Calor" }));
			Assert.That (wb.Worksheet ("Mapas de Calor").Pictures.Count, Is.EqualTo (3), "sin datos de posición también se incrustan las tres pistas");
			Assert.That (wb.Worksheet ("Quintetos").Cell (2, 2).GetString (), Does.Contain ("Sin quinteto"));
		}
	}
}
