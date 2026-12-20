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
using System.Text;
using AnalizadorMatch.App.Export;
using AnalizadorMatch.App.ViewModels;
using MigraDoc.DocumentObjectModel.Tables;
using NUnit.Framework;

namespace Tests.App
{
	public class TestPdfReport
	{
		static List<StatRow> Categories () => new List<StatRow> {
			new StatRow { Name = "Tiro", Count = 3, TotalMs = 0 },
			new StatRow { Name = "Falta cometida", Count = 0, TotalMs = 0 },
		};

		static List<PlayerStatRow> Players () => new List<PlayerStatRow> {
			new PlayerStatRow { Label = "Dorsal 7 Ana", Events = 4, Shots = 2, OnTarget = 1, Goals = 1 },
		};

		// Modelo del documento: no necesita fuentes del sistema, así que se prueba en cualquier plataforma
		[Test]
		public void DocumentHasCategoriesAndPlayersTablesWithoutEmptyCategories ()
		{
			var doc = PdfReport.Build ("Local – Visitante", "Resumen", Categories (), Players ());
			var tables = doc.Sections [0].Elements.OfType<Table> ().ToList ();
			Assert.That (tables.Count, Is.EqualTo (2));
			Assert.That (tables [0].Rows.Count, Is.EqualTo (2), "cabecera + la categoría con eventos");
			Assert.That (tables [1].Rows.Count, Is.EqualTo (2), "cabecera + un jugador");
			Assert.That (doc.Info.Title, Is.EqualTo ("Local – Visitante"));
		}

		[Test]
		public void NoPlayersMeansNoPlayersTable ()
		{
			var doc = PdfReport.Build ("T", "", Categories (), null);
			Assert.That (doc.Sections [0].Elements.OfType<Table> ().Count (), Is.EqualTo (1));
		}

		// Renderizado con las fuentes instaladas en Windows; en Linux PDFsharp Core no encuentra fuentes del sistema
		[Test]
		public void RendersAPdfFile ()
		{
			Assume.That (OperatingSystem.IsWindows (), "el renderizado PDF se verifica en Windows");
			var doc = PdfReport.Build ("Local – Visitante", "Resumen", Categories (), Players ());
			using var ms = new MemoryStream ();
			PdfReport.Render (doc, ms);
			Assert.That (Encoding.ASCII.GetString (ms.ToArray (), 0, 5), Is.EqualTo ("%PDF-"));
		}
	}
}
