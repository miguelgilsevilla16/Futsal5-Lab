//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using Futsal5Lab.Multimedia.GStreamer.Interop;

namespace Futsal5Lab.Multimedia.GStreamer
{
	/// <summary>
	/// Arranca GStreamer y carga los complementos del reproductor por adelantado (en segundo plano al abrir la app),
	/// para que abrir el primer partido no congele la ventana mientras se leen el registro y las DLL de los complementos.
	/// </summary>
	public static class GstPreload
	{
		static readonly string[] Elements = {
			"playbin", "uridecodebin", "decodebin", "videoconvert", "videoscale", "audioconvert", "volume",
			"d3d11videosink", "autoaudiosink", "qtdemux", "matroskademux", "h264parse", "avdec_h264", "d3d11h264dec"
		};

		/// <summary>No lanza: si GStreamer falta, el aviso llega al abrir un vídeo como siempre.</summary>
		public static void Run ()
		{
			try {
				Gst.Init ();
				foreach (var name in Elements) {
					IntPtr e = Native.gst_element_factory_make (name, null);
					if (e == IntPtr.Zero)
						continue;
					Native.g_object_ref_sink (e);
					Native.gst_object_unref (e);
				}
			} catch (Exception) {
			}
		}
	}
}
