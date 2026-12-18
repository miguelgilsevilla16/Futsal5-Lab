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
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using SkiaSharp;
using AnalizadorMatch.App.Drawing;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;

namespace Tests.App
{
	public class TestFrameSketch
	{
		static SKBitmap Black (int w = 100, int h = 100)
		{
			var b = new SKBitmap (w, h);
			b.Erase (SKColors.Black);
			return b;
		}

		static SketchShape Shape (string kind, double x1, double y1, double x2, double y2, string text = null) =>
			new SketchShape { Kind = kind, X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Text = text, Color = "#FF0000" };

		[Test]
		public void LineIsDrawnWhereItIsAskedAndTheFrameIsNotChanged ()
		{
			using var frame = Black ();
			using var outBmp = FrameDrawingRenderer.Render (frame, new [] { Shape ("line", 0, 0.5, 1, 0.5) });
			Assert.That (outBmp.GetPixel (50, 50), Is.EqualTo (SKColors.Red), "la línea pasa por el centro");
			Assert.That (frame.GetPixel (50, 50), Is.EqualTo (SKColors.Black), "el fotograma original no se toca");
		}

		[Test]
		public void ArrowHasAHeadAndCircleIsDrawn ()
		{
			using var frame = Black ();
			using var arrow = FrameDrawingRenderer.Render (frame, new [] { Shape ("arrow", 0.1, 0.5, 0.9, 0.5) });
			// La punta está en (90, 50); los trazos de la punta salen hacia atrás y a los lados
			Assert.That (CountRed (arrow, 80, 40, 90, 60), Is.GreaterThan (CountRed (frame, 80, 40, 90, 60)), "la punta de la flecha se dibuja");

			using var circle = FrameDrawingRenderer.Render (frame, new [] { Shape ("circle", 0.5, 0.5, 0.5, 0.8) });
			Assert.That (CountRed (circle, 0, 0, 100, 100), Is.GreaterThan (0), "el círculo se dibuja");
		}

		[Test]
		public void TextAndPngAreProduced ()
		{
			using var frame = Black ();
			using var text = FrameDrawingRenderer.Render (frame, new [] { Shape ("text", 0.2, 0.2, 0.2, 0.2, "Presión") });
			Assert.That (CountRed (text, 0, 0, 100, 100), Is.GreaterThan (0), "el texto deja píxeles");
			byte [] png = FrameDrawingRenderer.ToPng (text);
			Assert.That (png [0], Is.EqualTo (0x89));
			Assert.That (System.Text.Encoding.ASCII.GetString (png, 1, 3), Is.EqualTo ("PNG"));
		}

		static int CountRed (SKBitmap b, int x0, int y0, int x1, int y1)
		{
			int n = 0;
			for (int y = y0; y < y1; y++)
				for (int x = x0; x < x1; x++) {
					var c = b.GetPixel (x, y);
					if (c.Red > 200 && c.Green < 80 && c.Blue < 80)
						n++;
				}
			return n;
		}

		[AvaloniaTest]
		public void OpenDrawSaveAndLoadKeepTheShapesAtTheFrameTime ()
		{
			var project = new AnalizadorMatch.Core.Store.Project ();
			int saves = 0, now = 61000;
			var vm = new DrawingViewModel (project, () => now, ms => Black (), () => saves++);

			vm.OpenCommand.Execute (null);
			Assert.That (vm.IsOpen, Is.True);

			vm.SetToolCommand.Execute ("line");
			Assert.That (vm.Add (0.1, 0.1, 0.9, 0.9), Is.True);
			Assert.That (vm.Add (0.5, 0.5, 0.5, 0.5), Is.False, "un clic suelto no dibuja");
			Assert.That (vm.Shapes.Count, Is.EqualTo (1));

			vm.UndoCommand.Execute (null);
			Assert.That (vm.Shapes.Count, Is.EqualTo (0));

			vm.SaveCommand.Execute (null);
			Assert.That (saves, Is.EqualTo (0), "no se guarda si no hay nada dibujado");

			vm.SetToolCommand.Execute ("circle");
			vm.Add (0.5, 0.5, 0.5, 0.7);
			vm.SaveCommand.Execute (null);
			Assert.That (saves, Is.EqualTo (1));
			Assert.That (project.FrameSketches.Count, Is.EqualTo (1));
			Assert.That (project.FrameSketches [0].TimeMs, Is.EqualTo (61000));
			Assert.That (vm.Saved.Count, Is.EqualTo (1));

			vm.ClearCommand.Execute (null);
			vm.LoadCommand.Execute (vm.Saved [0]);
			Assert.That (vm.Shapes.Select (s => s.Kind).ToList (), Is.EqualTo (new [] { "circle" }));

			vm.CloseCommand.Execute (null);
			Assert.That (vm.IsOpen, Is.False);
		}

		[AvaloniaTest]
		public void TextToolNeedsText ()
		{
			var project = new AnalizadorMatch.Core.Store.Project ();
			var vm = new DrawingViewModel (project, () => 0, ms => Black (), () => { });
			vm.OpenCommand.Execute (null);
			vm.SetToolCommand.Execute ("text");
			vm.Text = "  ";
			Assert.That (vm.Add (0.3, 0.3, 0.3, 0.3), Is.False);
			vm.Text = "Presión alta";
			Assert.That (vm.Add (0.3, 0.3, 0.3, 0.3), Is.True);
			Assert.That (vm.Shapes [0].Text, Is.EqualTo ("Presión alta"));
		}
	}
}
