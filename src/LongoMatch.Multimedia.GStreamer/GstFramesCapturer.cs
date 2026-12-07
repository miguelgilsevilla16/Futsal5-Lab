//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Runtime.InteropServices;
using LongoMatch.Core.Common;
using LongoMatch.Core.Interfaces.Multimedia;
using LongoMatch.Core.Store;
using LongoMatch.Multimedia.GStreamer.Interop;
using SkiaSharp;

namespace LongoMatch.Multimedia.GStreamer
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

		public bool Open (string uri)
		{
			Close ();
			IntPtr error;
			pipeline = Native.gst_element_factory_make ("playbin", "frames-capturer");
			if (pipeline == IntPtr.Zero)
				throw new GstException ("playbin is not available");
			Native.g_object_ref_sink (pipeline);
			Native.gst_util_set_object_arg (pipeline, "uri", Gst.ToUri (uri));
			Native.gst_util_set_object_arg (pipeline, "flags", "video");

			IntPtr sinkBin = Native.gst_parse_bin_from_description (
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
