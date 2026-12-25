//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia.Headless.NUnit;
using Futsal5Lab.App.Export;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using NUnit.Framework;
using PdfSharp.Fonts;

namespace Tests.App
{
	public class TestPdfReport
	{
		string dir;

		[SetUp]
		public void SetUp () => dir = Path.Combine (Path.GetTempPath (), "am-pdf-" + Guid.NewGuid ().ToString ("N"));

		[TearDown]
		public void TearDown ()
		{
			if (Directory.Exists (dir))
				Directory.Delete (dir, true);
		}

		// Modelo del documento: no necesita fuentes, así que se prueba en cualquier plataforma
		[Test]
		public void SmallReportHasSummaryOnlyAndNoEmptySections ()
		{
			var r = new PdfMatchReport { Title = "Local – Visitante", Subtitle = "Liga" };
			r.Cards.Add (("GOLES", "1 – 0", "Local – Visitante"));
			r.Categories.Add (new PdfCategory ("Tiro", "#1E293B", 3, "100 %", "0:10", "0:03"));
			var doc = PdfReport.Build (r);
			Assert.That (doc.Sections.Count, Is.EqualTo (1), "sin jugadores, quintetos ni mapas no hay más páginas");
			Assert.That (doc.Info.Title, Is.EqualTo ("Local – Visitante"));
		}

		// Primera versión (22/12/2026): el gol cuenta como tiro a puerta y cada jugador lleva sus tarjetas
		[AvaloniaTest]
		public void GoalsCountAsShotsOnTargetAndCardsArePerPlayer ()
		{
			var st = ReportFixture.Build (dir, cards: true);
			var scorer = st.PlayerRows.First (r => r.Goals == 1);
			Assert.That ((scorer.Shots, scorer.OnTarget), Is.EqualTo ((2, 2)), "tiro a puerta + gol = 2 tiros, 2 a puerta");
			var m = st.PdfModel ();
			Assert.That (m.Players.First (p => p.Label == scorer.Label).Accuracy, Is.EqualTo ("100 %"));
			Assert.That (m.Players.Sum (p => p.Yellow), Is.EqualTo (1));
			Assert.That (m.Players.Sum (p => p.Red), Is.EqualTo (1));
			Assert.That (m.Players.Single (p => p.Red == 1).Label, Does.StartWith ("3"));
			// Las tarjetas restan en la valoración: pérdida (−2) + roja (−3)
			Assert.That (m.Players.Single (p => p.Red == 1).Pir, Is.EqualTo (-5));

			var ms = new MemoryStream ();
			st.SaveExcel (ms);
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			var js = wb.Worksheet ("Jugadores");
			var head = js.Row (1).CellsUsed ().Select (c => c.GetString ()).ToList ();
			int yellow = head.IndexOf ("Amarillas") + 1, red = head.IndexOf ("Rojas") + 1;
			Assert.That (yellow, Is.GreaterThan (0));
			Assert.That (red, Is.EqualTo (yellow + 1));
			int total = js.LastRowUsed ().RowNumber ();
			var rows = Enumerable.Range (2, total - 1).Where (r => js.Cell (r, 1).GetString () != "" && js.Cell (r, 1).GetString () != "Total").ToList ();
			Assert.That (rows.Sum (r => js.Cell (r, yellow).GetValue<double?> () ?? 0), Is.EqualTo (1));
			Assert.That (rows.Sum (r => js.Cell (r, red).GetValue<double?> () ?? 0), Is.EqualTo (1));
			int pir = head.IndexOf ("Valoración (PIR)") + 1;
			int redRow = rows.Single (r => (js.Cell (r, red).GetValue<double?> () ?? 0) == 1);
			Assert.That (js.Cell (redRow, pir).Value.GetNumber (), Is.EqualTo (-5), "la fórmula del Excel usa los pesos de las tarjetas");
			var weightLabels = js.Column (head.IndexOf ("Valoración (PIR)") + 4).CellsUsed ().Select (c => c.GetString ()).ToList ();
			Assert.That (weightLabels, Does.Contain ("Amarilla").And.Contain ("Roja o doble amarilla"));
		}

		[AvaloniaTest]
		public void FullMatchReportHasTheSameSectionsAsTheExcel ()
		{
			var st = ReportFixture.Build (dir);
			var m = st.PdfModel ();
			Assert.That (m.Cards.Count, Is.EqualTo (5));
			Assert.That (m.Cards [0].Value, Is.EqualTo ("1 – 1"));
			Assert.That (m.Team.Select (t => t.Concept), Does.Contain ("Asistencia jugada"), "acciones personalizadas como en el Excel");
			Assert.That (m.CompareChart, Is.Not.Null);
			Assert.That (m.CategoriesChart, Is.Not.Null);
			Assert.That (m.MinutesChart, Is.Not.Null);
			Assert.That (m.Fives.Select (f => f.Label), Is.EquivalentTo (new [] { "1 · 2 · 3 · 4 · 5", "1 · 2 · 3 · 4 · 6" }));
			Assert.That (m.Maps.Count, Is.EqualTo (3));
			Assert.That (m.QuickRead.Count, Is.EqualTo (4));

			var doc = PdfReport.Build (m);
			Assert.That (doc.Sections.Count, Is.EqualTo (5), "resumen, jugadores y quintetos (horizontal), mapas, registro por bloques, todos por orden");
			Assert.That (doc.Sections [1].PageSetup.Orientation, Is.EqualTo (Orientation.Landscape));
		}

		// Registro de eventos por minuto: en el PDF por bloques y todos por orden; en el Excel, tabla dinámica para elegir los eventos
		[AvaloniaTest]
		public void EventLogByMinuteInPdfAndExcelPivot ()
		{
			var st = ReportFixture.Build (dir);
			var log = st.EventLog ();
			Assert.That (log.Count, Is.GreaterThan (5));
			Assert.That (log.Select (e => e.Minute).Where (x => x != "").ToList (), Is.Ordered, "en orden de partido");
			Assert.That (log.All (e => e.Span == "Sin minuto" || e.Span.EndsWith ("'")));
			Assert.That (log.Select (e => e.Group).Distinct ().Count (), Is.GreaterThan (1), "eventos de varios bloques");

			var m = st.PdfModel ();
			Assert.That (m.Events.Count, Is.EqualTo (log.Count));
			var doc = PdfReport.Build (m);
			string Text (MigraDoc.DocumentObjectModel.Section sec) => string.Join ("|", sec.Elements.OfType<MigraDoc.DocumentObjectModel.Paragraph> ()
				.Select (p => string.Concat (p.Elements.OfType<MigraDoc.DocumentObjectModel.Text> ().Select (t => t.Content))));
			var blocks = doc.Sections [doc.Sections.Count - 2];
			var ordered = doc.Sections [doc.Sections.Count - 1];
			Assert.That (Text (blocks), Does.Contain ("Registro de eventos por bloques"));
			int tables = blocks.Elements.OfType<MigraDoc.DocumentObjectModel.Tables.Table> ().Count ();
			Assert.That (tables, Is.EqualTo (log.Select (e => e.Group).Distinct ().Count ()), "una tabla por bloque");
			Assert.That (Text (ordered), Does.Contain ("Todos los eventos por orden"));
			var all = ordered.Elements.OfType<MigraDoc.DocumentObjectModel.Tables.Table> ().Single ();
			Assert.That (all.Rows.Count, Is.EqualTo (log.Count + 1), "cabecera + un evento por fila");

			var ms = new MemoryStream ();
			st.SaveExcel (ms);
			string shots = System.Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
			if (!string.IsNullOrEmpty (shots))
				File.WriteAllBytes (Path.Combine (shots, "registro.xlsx"), ms.ToArray ());
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			var pt = wb.Worksheet ("Eventos por minuto").PivotTables.Single ();
			Assert.That (pt.ReportFilters.Select (f => f.SourceName), Is.EqualTo (new [] { "Evento", "Bloque", "Parte" }));
			Assert.That (pt.RowLabels.Select (f => f.SourceName), Is.EqualTo (new [] { "Tramo", "Minuto", "Categoría", "Jugadores" }));
			var tl = wb.Worksheet ("Línea Temporal");
			Assert.That (tl.LastRowUsed ().RowNumber (), Is.EqualTo (log.Count + 1));
			Assert.That (tl.Cell (2, 5).GetString (), Is.EqualTo (log [0].Category));
		}

		// Las cifras del PDF salen de los mismos cálculos que el Excel: el MVP coincide con la fórmula del Excel
		[AvaloniaTest]
		public void QuickReadMatchesTheExcelFormulas ()
		{
			var st = ReportFixture.Build (dir);
			var m = st.PdfModel ();
			using var ms = new MemoryStream ();
			st.SaveExcel (ms);
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			var rs = wb.Worksheet ("Resumen y Equipo");
			var mvpRow = rs.CellsUsed ().First (c => c.GetString () == "MVP (mayor valoración PIR)").Address.RowNumber;
			Assert.That (m.QuickRead [0].Who, Is.EqualTo (rs.Cell (mvpRow, 2).GetString ()));
			Assert.That (m.QuickRead [0].Value, Is.EqualTo (rs.Cell (mvpRow, 3).GetDouble ().ToString ("0.0", System.Globalization.CultureInfo.GetCultureInfo ("es-ES"))));
			var fiveRow = mvpRow + 3;
			Assert.That (m.QuickRead [3].Who, Is.EqualTo (rs.Cell (fiveRow, 2).GetString ()));
		}

		// Portero-jugador: sale el portero (1) a los 15:00 por el 7 y se juega con PJ hasta el final de la parte (20:00)
		[AvaloniaTest]
		public void FlyingKeeperTimeReachesStatisticsExcelAndPdf ()
		{
			var st = ReportFixture.Build (dir);
			var p = (Futsal5Lab.Core.Store.Project)typeof (Futsal5Lab.App.ViewModels.StatisticsViewModel)
				.GetField ("project", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue (st);
			var squad = p.LocalTeamTemplate.List.OrderBy (x => x.Number).ToList ();
			Futsal5Lab.App.ViewModels.Lineups.Substitute (p, false, new [] { squad [0] }, new [] { squad [6] }, 900000, true);
			st.Refresh ();
			Assert.That (st.FlyingKeeperText, Does.StartWith ("Portero-jugador: 5:00 jugados"));

			using var ms = new MemoryStream ();
			st.SaveExcel (ms);
			ms.Position = 0;
			using var wb = new ClosedXML.Excel.XLWorkbook (ms);
			var row = wb.Worksheet ("Minutos").CellsUsed ().First (c => c.GetString () == "Portero-jugador (tiempo total)").Address.RowNumber;
			Assert.That (wb.Worksheet ("Minutos").Cell (row, 4).GetDouble (), Is.EqualTo (300));

			var m = st.PdfModel ();
			Assert.That (m.QuickRead.Any (q => q.Label.StartsWith ("Portero-jugador") && q.Who == "5:00 jugados"));
		}

		// Renderizado: en Windows con las fuentes del sistema; en Linux con Liberation Sans (mismas medidas que Arial), solo en la prueba
		[AvaloniaTest]
		public void RendersAPdfFile ()
		{
			if (!OperatingSystem.IsWindows ()) {
				Assume.That (File.Exists (LiberationResolver.REGULAR), "falta Liberation Sans para renderizar en Linux");
				if (GlobalFontSettings.FontResolver == null)
					GlobalFontSettings.FontResolver = new LiberationResolver ();
			}
			var st = ReportFixture.Build (dir);
			var doc = PdfReport.Build (st.PdfModel ());
			using var ms = new MemoryStream ();
			PdfReport.Render (doc, ms);
			var bytes = ms.ToArray ();
			Assert.That (Encoding.ASCII.GetString (bytes, 0, 5), Is.EqualTo ("%PDF-"));
			string outFile = Environment.GetEnvironmentVariable ("AM_PDF_OUT");
			if (!string.IsNullOrEmpty (outFile))
				File.WriteAllBytes (outFile, bytes);
		}

		sealed class LiberationResolver : IFontResolver
		{
			public const string REGULAR = "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf";
			const string BOLD = "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf";

			public FontResolverInfo ResolveTypeface (string familyName, bool bold, bool italic) =>
				new FontResolverInfo (bold ? "lib-bold" : "lib-regular");

			public byte[] GetFont (string faceName) => File.ReadAllBytes (faceName == "lib-bold" ? BOLD : REGULAR);
		}
	}
}
