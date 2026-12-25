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
using SkiaSharp;
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Multimedia.GStreamer;

namespace Futsal5Lab.App.Scoreboard
{
	/// <summary>Fotogramas del vídeo del proyecto con un segundo pipeline GStreamer (independiente del reproductor).</summary>
	public class GstFrameSource : ICropSource
	{
		readonly GstFramesCapturer capturer = new GstFramesCapturer ();
		readonly string path;
		int step = -1;

		public GstFrameSource (string path)
		{
			this.path = path;
			Reopen (0);
		}

		void Reopen (int stepMs)
		{
			if (step == stepMs)
				return;
			if (!capturer.Open (path, stepMs))
				throw new InvalidOperationException ("No se pudo abrir el vídeo");
			step = stepMs;
		}

		public SKBitmap GetFrame (int ms)
		{
			var img = capturer.GetFrame (new Time (ms), true, 960, 540);
			return img?.Value;
		}

		/// <summary>Fotograma a la resolución del vídeo (para exportarlo).</summary>
		public SKBitmap GetFullFrame (int ms) => capturer.GetFrame (new Time (ms), true)?.Value;

		public IEnumerable<SKBitmap> Sequence (int startMs, int count, int stepMs)
		{
			Reopen (stepMs);
			foreach (var img in capturer.Sequence (new Time (startMs), count, 960, 540))
				yield return img.Value;
		}

		/// <summary>Zona a resolución nativa a ritmo fijo (el recorte se hace en GStreamer). Incluye 2 px de borde por lado.</summary>
		public IEnumerable<ClockReader.Frame> Clock (int left, int top, int width, int height, int videoWidth, int videoHeight, int startMs, int endMs, int stepMs)
		{
			if (!capturer.OpenCrop (path, left - 2, top - 2, width + 4, height + 4, videoWidth, videoHeight, stepMs))
				throw new InvalidOperationException ("No se pudo abrir el vídeo");
			step = -1;   // la siguiente lectura normal vuelve a abrir el vídeo
			foreach (var f in capturer.CropSequence (startMs, endMs))
				yield return new ClockReader.Frame (f.Ms, f.Rgb) { Width = f.Width, Height = f.Height };
		}

		public void Dispose () => capturer.Dispose ();
	}
}
