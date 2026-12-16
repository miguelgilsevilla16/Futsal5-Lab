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
		public void HeatMapWithoutPointsIsAPitchImage ()
		{
			byte[] png = HeatMapRenderer.Render (new (double, double)[0]);
			Assert.That (png.Take (4).ToArray (), Is.EqualTo (PNG_SIGNATURE));
			using var bmp = SKBitmap.Decode (png);
			Assert.That (bmp.Width, Is.EqualTo (HeatMapRenderer.WIDTH));
			Assert.That (bmp.Height, Is.EqualTo (HeatMapRenderer.HEIGHT));
		}

		[Test]
		public void HeatMapWithPointsIsAPngOfThePitch ()
		{
			byte[] png = HeatMapRenderer.Render (new[] { (0.5, 0.5), (0.5, 0.5), (0.1, 0.9) });
			Assert.That (png.Take (4).ToArray (), Is.EqualTo (PNG_SIGNATURE));
			using var bmp = SKBitmap.Decode (png);
			Assert.That (bmp.Width, Is.EqualTo (HeatMapRenderer.WIDTH));
		}

		[Test]
		public void RampGoesFromBlueToRedWithGrowingOpacity ()
		{
			var low = HeatMapRenderer.Ramp (0f);
			var high = HeatMapRenderer.Ramp (1f);
			Assert.That (low.Blue, Is.GreaterThan (low.Red), "poca densidad: azul");
			Assert.That (high.Red, Is.GreaterThan (high.Blue), "mucha densidad: rojo");
			Assert.That (high.Alpha, Is.GreaterThan (low.Alpha));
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
