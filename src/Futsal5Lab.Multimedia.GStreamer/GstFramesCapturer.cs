//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Runtime.InteropServices;
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Interfaces.Multimedia;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Multimedia.GStreamer.Interop;
using SkiaSharp;

namespace Futsal5Lab.Multimedia.GStreamer
{
	/// <summary>
	/// Extrae fotogramas de un vídeo (miniaturas, captura de fotogramas, exportación PNG).
	/// playbin (solo vídeo) → videoconvert/videoscale a RGBA con píxel cuadrado → appsink.
	/// </summary>
	public class GstFramesCapturer : IFramesCapturer, IDisposable
	{
		static readonly TimeSpan StateTimeout = TimeSpan.FromSeconds (10);

		IntPtr pipeline;
		IntPtr appsink;
		bool disposed;

		public GstFramesCapturer ()
		{
			Gst.Init ();
		}

		/// <summary>Cada cuántos ms se entrega un fotograma en <see cref="Sequence"/> (0: sin submuestreo).</summary>
		public int SampleStepMs { get; private set; }

		public bool Open (string uri) => Open (uri, 0);

		/// <summary>
		/// Abre el vídeo. Con sampleStepMs > 0 se descartan antes de convertirlos los fotogramas que sobran, de modo que
		/// <see cref="Sequence"/> lee un tramo seguido sin buscar cada fotograma (buscar es lo más lento en vídeos largos).
		/// </summary>
		public bool Open (string uri, int sampleStepMs) => WithSoftwareFirst (flags => Open (uri, sampleStepMs, flags));

		// Leer fotogramas para analizarlos es mucho más rápido con el procesador: con la gráfica hay que traer cada
		// fotograma de vuelta a la memoria (en portátiles con gráfica integrada, unas 10 veces más lento).
		const string HARDWARE = "video", SOFTWARE = "video+force-sw-decoders";

		/// <summary>Abre con decodificador por software; si no lo hay para ese vídeo, con el que haya.</summary>
		bool WithSoftwareFirst (Func<string, bool> open)
		{
			try {
				if (open (SOFTWARE))
					return true;
			} catch (GstException) {
			}
			return open (HARDWARE);
		}

		bool Open (string uri, int sampleStepMs, string flags)
		{
			SampleStepMs = sampleStepMs;
			Close ();
			IntPtr error;
			pipeline = Native.gst_element_factory_make ("playbin", "frames-capturer");
			if (pipeline == IntPtr.Zero)
				throw new GstException ("playbin is not available");
			Native.g_object_ref_sink (pipeline);
			Native.gst_util_set_object_arg (pipeline, "uri", Gst.ToUri (uri));
			Native.gst_util_set_object_arg (pipeline, "flags", flags);

			IntPtr sinkBin = Native.gst_parse_bin_from_description (
				                 (sampleStepMs > 0 ? "videorate drop-only=true ! video/x-raw,framerate=" + (sampleStepMs >= 1000 ? "1/" + sampleStepMs / 1000 : (1000 / sampleStepMs) + "/1") + " ! " : "") +
				                 "videoconvert ! videoscale ! video/x-raw,format=RGBA,pixel-aspect-ratio=1/1 ! " +
				                 "appsink name=frames sync=false max-buffers=1 enable-last-sample=false",
				                 true, out error);
			Gst.ThrowIfError (error, "Could not create the frames sink");
			Gst.SetObjectProperty (pipeline, "video-sink", sinkBin);
			appsink = Native.gst_bin_get_by_name (sinkBin, "frames");

			Native.gst_element_set_state (pipeline, GstState.Paused);
			if (Gst.WaitState (pipeline, StateTimeout) == GstStateChangeReturn.Failure) {
				GstException ex = PopError ();
				Close ();
				if (ex != null)
					throw ex;
				return false;
			}
			return true;
		}

		public Image GetFrame (Time pos, bool accurate, int outwidth = -1, int outheight = -1)
		{
			if (pipeline == IntPtr.Zero)
				throw new InvalidOperationException ("No file opened");

			GstSeekFlags flags = GstSeekFlags.Flush | (accurate ? GstSeekFlags.Accurate : GstSeekFlags.KeyUnit);
			long position = (long)pos.MSeconds * Native.NSECOND_PER_MSECOND;
			long duration;
			if (Native.gst_element_query_duration (pipeline, GstFormat.Time, out duration) && duration > 0 &&
			    position >= duration) {
				// No se puede prerolar en el final exacto: retrocedemos un poco.
				position = Math.Max (0, duration - 100 * Native.NSECOND_PER_MSECOND);
			}
			if (!Native.gst_element_seek (pipeline, 1.0, GstFormat.Time, flags,
				    GstSeekType.Set, position, GstSeekType.None, -1)) {
				return null;
			}
			Gst.WaitState (pipeline, StateTimeout);

			IntPtr sample = Native.gst_app_sink_try_pull_preroll (appsink,
				                (ulong)(StateTimeout.TotalMilliseconds * Native.NSECOND_PER_MSECOND));
			if (sample == IntPtr.Zero)
				return null;
			try {
				Image img = SampleToImage (sample);
				if (img != null && outwidth > 0 && outheight > 0)
					img.ScaleInplace (outwidth, outheight);
				return img;
			} finally {
				Native.gst_mini_object_unref (sample);
			}
		}

		/// <summary>
		/// Fotogramas seguidos desde start, uno cada SampleStepMs (hay que abrir con sampleStepMs). Se lee el vídeo en
		/// reproducción rápida desde un único punto, sin buscar cada fotograma. Termina al llegar a count o al final.
		/// </summary>
		public System.Collections.Generic.IEnumerable<Image> Sequence (Time start, int count, int outwidth, int outheight)
		{
			if (pipeline == IntPtr.Zero || SampleStepMs <= 0)
				throw new InvalidOperationException ("Abrir con sampleStepMs > 0");
			long position = (long)start.MSeconds * Native.NSECOND_PER_MSECOND;
			if (!Native.gst_element_seek (pipeline, 1.0, GstFormat.Time, GstSeekFlags.Flush | GstSeekFlags.Accurate,
				    GstSeekType.Set, position, GstSeekType.None, -1))
				yield break;
			Gst.WaitState (pipeline, StateTimeout);
			Native.gst_element_set_state (pipeline, GstState.Playing);
			ulong timeout = (ulong)(StateTimeout.TotalMilliseconds * Native.NSECOND_PER_MSECOND);
			try {
				for (int i = 0; i < count; i++) {
					IntPtr sample = Native.gst_app_sink_try_pull_sample (appsink, timeout);
					if (sample == IntPtr.Zero)
						yield break;
					Image img;
					try {
						img = SampleToImage (sample);
					} finally {
						Native.gst_mini_object_unref (sample);
					}
					if (img == null)
						continue;
					if (outwidth > 0 && outheight > 0)
						img.ScaleInplace (outwidth, outheight);
					yield return img;
				}
			} finally {
				if (pipeline != IntPtr.Zero)
					Native.gst_element_set_state (pipeline, GstState.Paused);
			}
		}

		/// <summary>Fotograma recortado a resolución nativa: instante de presentación (ms de vídeo) y píxeles RGB24 sin relleno.</summary>
		public sealed class ClockFrame
		{
			public int Ms;
			public int Width, Height;
			public byte[] Rgb;
		}

		/// <summary>
		/// Abre el vídeo para leer una zona (por ejemplo el reloj del marcador) a resolución nativa y a un ritmo fijo.
		/// El recorte se hace en GStreamer antes de convertir, así no se convierte ni se copia el fotograma completo.
		/// left/top/width/height en píxeles nativos; se ajustan a pares (vídeo YUV 4:2:0).
		/// </summary>
		public bool OpenCrop (string uri, int left, int top, int width, int height, int videoWidth, int videoHeight, int stepMs) =>
			WithSoftwareFirst (flags => OpenCrop (uri, left, top, width, height, videoWidth, videoHeight, stepMs, flags));

		bool OpenCrop (string uri, int left, int top, int width, int height, int videoWidth, int videoHeight, int stepMs, string flags)
		{
			Close ();
			SampleStepMs = stepMs;
			// Dentro del fotograma (una zona pegada al borde no puede pedir un recorte negativo)
			left = Math.Clamp (left, 0, Math.Max (0, videoWidth - 2)) & ~1;
			top = Math.Clamp (top, 0, Math.Max (0, videoHeight - 2)) & ~1;
			width = Math.Min ((width + 1) & ~1, videoWidth - left);
			height = Math.Min ((height + 1) & ~1, videoHeight - top);
			int right = Math.Max (0, videoWidth - left - width), bottom = Math.Max (0, videoHeight - top - height);
			IntPtr error;
			pipeline = Native.gst_element_factory_make ("playbin", "clock-capturer");
			if (pipeline == IntPtr.Zero)
				throw new GstException ("playbin is not available");
			Native.g_object_ref_sink (pipeline);
			Native.gst_util_set_object_arg (pipeline, "uri", Gst.ToUri (uri));
			Native.gst_util_set_object_arg (pipeline, "flags", flags);
			IntPtr sinkBin = Native.gst_parse_bin_from_description (
				"videorate drop-only=true ! video/x-raw,framerate=" + (1000 / stepMs) + "/1 ! videoconvert ! " +
				"videocrop left=" + left + " top=" + top + " right=" + right + " bottom=" + bottom + " ! " +
				"videoconvert ! video/x-raw,format=RGBA ! appsink name=frames sync=false max-buffers=4 enable-last-sample=false",
				true, out error);
			Gst.ThrowIfError (error, "Could not create the clock sink");
			Gst.SetObjectProperty (pipeline, "video-sink", sinkBin);
			appsink = Native.gst_bin_get_by_name (sinkBin, "frames");
			Native.gst_element_set_state (pipeline, GstState.Paused);
			if (Gst.WaitState (pipeline, StateTimeout) == GstStateChangeReturn.Failure) {
				Close ();
				return false;
			}
			return true;
		}

		/// <summary>Lectura seguida de la zona abierta con <see cref="OpenCrop"/>, con el PTS real de cada fotograma.</summary>
		public System.Collections.Generic.IEnumerable<ClockFrame> CropSequence (int startMs, int endMs)
		{
			if (pipeline == IntPtr.Zero)
				throw new InvalidOperationException ("Abrir con OpenCrop");
			long position = (long)startMs * Native.NSECOND_PER_MSECOND;
			if (!Native.gst_element_seek (pipeline, 1.0, GstFormat.Time, GstSeekFlags.Flush | GstSeekFlags.Accurate,
				    GstSeekType.Set, position, GstSeekType.None, -1))
				yield break;
			Gst.WaitState (pipeline, StateTimeout);
			Native.gst_element_set_state (pipeline, GstState.Playing);
			ulong timeout = (ulong)(StateTimeout.TotalMilliseconds * Native.NSECOND_PER_MSECOND);
			try {
				while (true) {
					IntPtr sample = Native.gst_app_sink_try_pull_sample (appsink, timeout);
					if (sample == IntPtr.Zero)
						yield break;
					ClockFrame f = null;
					try {
						f = SampleToClockFrame (sample);
					} finally {
						Native.gst_mini_object_unref (sample);
					}
					if (f == null)
						continue;
					if (f.Ms >= endMs)
						yield break;
					yield return f;
				}
			} finally {
				if (pipeline != IntPtr.Zero)
					Native.gst_element_set_state (pipeline, GstState.Paused);
			}
		}

		// GstBuffer: GstMiniObject (64 bytes en 64 bits) + pool (8) + pts (guint64) + dts + duration
		const int BUFFER_PTS_OFFSET = 72;

		static ClockFrame SampleToClockFrame (IntPtr sample)
		{
			IntPtr caps = Native.gst_sample_get_caps (sample);
			IntPtr buffer = Native.gst_sample_get_buffer (sample);
			if (caps == IntPtr.Zero || buffer == IntPtr.Zero)
				return null;
			IntPtr s = Native.gst_caps_get_structure (caps, 0);
			if (!Native.gst_structure_get_int (s, "width", out int width) || !Native.gst_structure_get_int (s, "height", out int height) || width <= 0 || height <= 0)
				return null;
			long pts = Marshal.ReadInt64 (buffer, BUFFER_PTS_OFFSET);
			if (pts < 0)
				return null;   // GST_CLOCK_TIME_NONE
			GstMapInfo map = new GstMapInfo ();
			if (!Native.gst_buffer_map (buffer, ref map, GstMapFlags.Read))
				return null;
			try {
				int stride = width * 4;
				if ((long)map.size.ToUInt64 () < (long)stride * height)
					return null;
				var rgb = new byte[width * height * 3];
				var row = new byte[stride];
				for (int y = 0; y < height; y++) {
					Marshal.Copy (map.data + y * stride, row, 0, stride);
					for (int x = 0, o = y * width * 3; x < width; x++, o += 3) {
						rgb [o] = row [x * 4]; rgb [o + 1] = row [x * 4 + 1]; rgb [o + 2] = row [x * 4 + 2];
					}
				}
				return new ClockFrame { Ms = (int)(pts / Native.NSECOND_PER_MSECOND), Width = width, Height = height, Rgb = rgb };
			} finally {
				Native.gst_buffer_unmap (buffer, ref map);
			}
		}

		internal static Image SampleToImage (IntPtr sample)
		{
			IntPtr caps = Native.gst_sample_get_caps (sample);
			IntPtr buffer = Native.gst_sample_get_buffer (sample);
			if (caps == IntPtr.Zero || buffer == IntPtr.Zero)
				return null;
			int width, height;
			IntPtr s = Native.gst_caps_get_structure (caps, 0);
			if (!Native.gst_structure_get_int (s, "width", out width) ||
			    !Native.gst_structure_get_int (s, "height", out height) || width <= 0 || height <= 0)
				return null;

			GstMapInfo map = new GstMapInfo ();
			if (!Native.gst_buffer_map (buffer, ref map, GstMapFlags.Read))
				return null;
			try {
				int stride = width * 4; // RGBA: filas alineadas a 4 bytes, sin relleno
				if ((long)map.size.ToUInt64 () < (long)stride * height)
					return null;
				SKBitmap bmp = new SKBitmap (new SKImageInfo (width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
				IntPtr dst = bmp.GetPixels ();
				byte[] row = new byte[stride];
				for (int y = 0; y < height; y++) {
					Marshal.Copy (map.data + y * stride, row, 0, stride);
					Marshal.Copy (row, 0, dst + y * bmp.RowBytes, stride);
				}
				return new Image (bmp);
			} finally {
				Native.gst_buffer_unmap (buffer, ref map);
			}
		}

		GstException PopError ()
		{
			IntPtr bus = Native.gst_element_get_bus (pipeline);
			try {
				// El error puede publicarse justo después de que el cambio de estado falle.
				IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 1000UL * 1000000UL, GstMessageType.Error);
				if (msg == IntPtr.Zero)
					return null;
				try {
					return Gst.ParseError (msg);
				} finally {
					Native.gst_mini_object_unref (msg);
				}
			} finally {
				Native.gst_object_unref (bus);
			}
		}

		void Close ()
		{
			if (appsink != IntPtr.Zero) {
				Native.gst_object_unref (appsink);
				appsink = IntPtr.Zero;
			}
			if (pipeline != IntPtr.Zero) {
				Native.gst_element_set_state (pipeline, GstState.Null);
				Native.gst_object_unref (pipeline);
				pipeline = IntPtr.Zero;
			}
		}

		public void Dispose ()
		{
			if (!disposed) {
				Close ();
				disposed = true;
			}
			GC.SuppressFinalize (this);
		}

		~GstFramesCapturer ()
		{
			// Los elementos de GStreamer deben liberarse aunque no se llame a Dispose.
			if (!disposed && pipeline != IntPtr.Zero) {
				Native.gst_element_set_state (pipeline, GstState.Null);
				Native.gst_object_unref (pipeline);
			}
		}
	}
}
