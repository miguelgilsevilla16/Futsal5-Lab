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
using AnalizadorMatch.Core.Store;
using SkiaSharp;

namespace AnalizadorMatch.App.Drawing
{
	/// <summary>Dibuja formas sobre una copia del fotograma (el original no se modifica).</summary>
	public static class FrameDrawingRenderer
	{
		const float HEAD_ANGLE = 0.44f; // ~25º

		public static SKBitmap Render (SKBitmap frame, IEnumerable<SketchShape> shapes)
		{
			var bmp = frame.Copy ();
			using var canvas = new SKCanvas (bmp);
			foreach (var s in shapes)
				Draw (canvas, bmp.Width, bmp.Height, s);
			return bmp;
		}

		public static byte [] ToPng (SKBitmap bmp)
		{
			using var img = SKImage.FromBitmap (bmp);
			using var data = img.Encode (SKEncodedImageFormat.Png, 100);
			return data.ToArray ();
		}

		static void Draw (SKCanvas c, int w, int h, SketchShape s)
		{
			var a = new SKPoint ((float)(s.X1 * w), (float)(s.Y1 * h));
			var b = new SKPoint ((float)(s.X2 * w), (float)(s.Y2 * h));
			var color = SKColor.TryParse (s.Color ?? "", out var parsed) ? parsed : SKColors.Orange;
			switch (s.Kind) {
			case "line":
				Stroke (c, w, color, a, b);
				break;
			case "arrow":
				Stroke (c, w, color, a, b);
				Head (c, w, color, a, b);
				break;
			case "circle": {
				float r = (float)Math.Sqrt (Math.Pow (b.X - a.X, 2) + Math.Pow (b.Y - a.Y, 2));
				using var paint = StrokePaint (w, color);
				c.DrawCircle (a, r, paint);
				break;
			}
			case "text": {
				using var font = new SKFont (SKTypeface.Default, Math.Max (14f, w / 50f));
				using var fill = new SKPaint { Color = color, IsAntialias = true };
				c.DrawText (s.Text ?? "", a.X, a.Y, SKTextAlign.Left, font, fill);
				break;
			}
			}
		}

		static SKPaint StrokePaint (int w, SKColor color) => new SKPaint {
			Color = color, IsAntialias = true, Style = SKPaintStyle.Stroke,
			StrokeWidth = Math.Max (2f, w / 200f), StrokeCap = SKStrokeCap.Round
		};

		static void Stroke (SKCanvas c, int w, SKColor color, SKPoint a, SKPoint b)
		{
			using var paint = StrokePaint (w, color);
			c.DrawLine (a, b, paint);
		}

		// Dos trazos cortos desde la punta, girados ±25º respecto al sentido de la flecha
		static void Head (SKCanvas c, int w, SKColor color, SKPoint a, SKPoint b)
		{
			float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt (dx * dx + dy * dy);
			if (len <= 0)
				return;
			float ux = -dx / len, uy = -dy / len, L = Math.Max (12f, w / 40f);
			var left = new SKPoint (b.X + L * (ux * (float)Math.Cos (HEAD_ANGLE) - uy * (float)Math.Sin (HEAD_ANGLE)),
				b.Y + L * (ux * (float)Math.Sin (HEAD_ANGLE) + uy * (float)Math.Cos (HEAD_ANGLE)));
			var right = new SKPoint (b.X + L * (ux * (float)Math.Cos (-HEAD_ANGLE) - uy * (float)Math.Sin (-HEAD_ANGLE)),
				b.Y + L * (ux * (float)Math.Sin (-HEAD_ANGLE) + uy * (float)Math.Cos (-HEAD_ANGLE)));
			using var paint = StrokePaint (w, color);
			c.DrawLine (b, left, paint);
			c.DrawLine (b, right, paint);
		}
	}
}
