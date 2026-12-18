//
//  Copyright (C) 2011 Andoni Morales Alastruey
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 2 of the License, or
//  (at your option) any later version.
//
//  Reescrito sobre gst-pbutils (GstDiscoverer) de GStreamer 1.x; antes usaba
//  lgm_discover_uri de libcesarplayer. Mantiene la misma lógica de cálculo.
//
using System;
using System.Runtime.InteropServices;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Interfaces.Multimedia;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Multimedia.GStreamer.Interop;

namespace AnalizadorMatch.Multimedia.GStreamer
{
	public class GstDiscoverer : IDiscoverer
	{
		const int THUMBNAIL_MAX_HEIGHT = 72;
		const int THUMBNAIL_MAX_WIDTH = 96;
		const ulong TIMEOUT_NS = 15UL * 1000 * 1000 * 1000;

		public GstDiscoverer ()
		{
			Gst.Init ();
		}

		public MediaFile DiscoverFile (string filePath, bool takeScreenshot = true)
		{
			IntPtr error;
			string uri = Gst.ToUri (filePath);
			IntPtr discoverer = Native.gst_discoverer_new (TIMEOUT_NS, out error);
			Gst.ThrowIfError (error, "Could not create the discoverer");
			IntPtr info = IntPtr.Zero;
			try {
				info = Native.gst_discoverer_discover_uri (discoverer, uri, out error);
				if (error != IntPtr.Zero) {
					throw new GstException (Catalog.GetString ("Could not parse file:") + " " + filePath +
					": " + Gst.TakeError (error));
				}
				if (info == IntPtr.Zero || Native.gst_discoverer_info_get_result (info) != 0) {
					throw new GstException (Catalog.GetString ("Could not parse file:") + " " + filePath);
				}
				return Build (filePath, info, takeScreenshot);
			} finally {
				if (info != IntPtr.Zero)
					Native.g_object_unref (info);
				Native.g_object_unref (discoverer);
			}
		}

		MediaFile Build (string filePath, IntPtr info, bool takeScreenshot)
		{
			uint width = 0, height = 0, fps = 0;
			double par = 1;
			string container = null, videoCodec = null, audioCodec = null;
			Image preview = null;

			/* From nanoseconds to milliseconds */
			ulong durationNs = Native.gst_discoverer_info_get_duration (info);
			long duration = durationNs == Native.CLOCK_TIME_NONE ? 0 : (long)(durationNs / 1000000UL);

			IntPtr containers = Native.gst_discoverer_info_get_container_streams (info);
			if (containers != IntPtr.Zero) {
				container = Describe (Marshal.ReadIntPtr (containers));
				Native.gst_discoverer_stream_info_list_free (containers);
			}
			if (container == null) {
				// Algunos demuxers no aparecen en la lista de contenedores: usar la raíz
				// de la topología, que es el contenedor cuando existe.
				IntPtr top = Native.gst_discoverer_info_get_stream_info (info);
				if (top != IntPtr.Zero) {
					container = Describe (top);
					Native.g_object_unref (top);
				}
			}

			IntPtr videos = Native.gst_discoverer_info_get_video_streams (info);
			bool hasVideo = false;
			if (videos != IntPtr.Zero) {
				IntPtr v = Marshal.ReadIntPtr (videos); // GList->data
				if (!Native.gst_discoverer_video_info_is_image (v)) {
					hasVideo = true;
					videoCodec = Describe (v);
					width = Native.gst_discoverer_video_info_get_width (v);
					height = Native.gst_discoverer_video_info_get_height (v);
					uint fpsN = Native.gst_discoverer_video_info_get_framerate_num (v);
					uint fpsD = Native.gst_discoverer_video_info_get_framerate_denom (v);
					uint parN = Native.gst_discoverer_video_info_get_par_num (v);
					uint parD = Native.gst_discoverer_video_info_get_par_denom (v);
					fps = fpsD == 0 ? 0 : fpsN / fpsD;
					par = parD == 0 || parN == 0 ? 1 : (double)parN / parD;
				}
				Native.gst_discoverer_stream_info_list_free (videos);
			}

			IntPtr audios = Native.gst_discoverer_info_get_audio_streams (info);
			bool hasAudio = audios != IntPtr.Zero;
			if (hasAudio) {
				audioCodec = Describe (Marshal.ReadIntPtr (audios));
				Native.gst_discoverer_stream_info_list_free (audios);
			}

			if (hasVideo && takeScreenshot) {
				using (GstFramesCapturer thumbnailer = new GstFramesCapturer ()) {
					if (thumbnailer.Open (filePath)) {
						Time pos = new Time { TotalSeconds = 2 };
						if (duration > 0 && pos.MSeconds >= duration)
							pos = new Time ((int)(duration / 2));
						preview = thumbnailer.GetFrame (pos, false, THUMBNAIL_MAX_WIDTH, THUMBNAIL_MAX_HEIGHT);
					}
				}
			}

			return new MediaFile (filePath, duration, (ushort)fps, hasAudio, hasVideo,
				container, videoCodec, audioCodec, width, height, par, preview, null);
		}

		static string Describe (IntPtr streamInfo)
		{
			if (streamInfo == IntPtr.Zero)
				return null;
			IntPtr caps = Native.gst_discoverer_stream_info_get_caps (streamInfo);
			if (caps == IntPtr.Zero)
				return null;
			try {
				return Gst.TakeString (Native.gst_pb_utils_get_codec_description (caps));
			} finally {
				Native.gst_mini_object_unref (caps);
			}
		}

		public void Dispose ()
		{
		}
	}
}
