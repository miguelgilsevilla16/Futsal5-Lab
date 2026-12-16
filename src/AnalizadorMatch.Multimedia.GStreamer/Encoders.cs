//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Multimedia.GStreamer.Interop;

namespace AnalizadorMatch.Multimedia.GStreamer
{
	/// <summary>
	/// Traduce un perfil de codificación del modelo (EncodingProfile/EncodingQuality)
	/// a elementos GStreamer disponibles en el sistema, eligiendo alternativas libres.
	/// Las descripciones solo contienen nombres de elementos y números: nunca texto
	/// del usuario (los títulos y rutas se asignan después como propiedades).
	/// </summary>
	internal static class Encoders
	{
		static string First (params string[] factories)
		{
			foreach (string f in factories) {
				if (Gst.HasElement (f))
					return f;
			}
			return null;
		}

		public static string Video (VideoEncoderType type, uint kbps)
		{
			uint bps = kbps * 1000;
			string f;
			switch (type) {
			case VideoEncoderType.H264:
				f = First ("x264enc", "openh264enc", "mfh264enc");
				if (f == "x264enc")
					// Sin fotogramas B: al concatenar fragmentos, sus DTS negativos crean huecos en MP4.
					return string.Format ("x264enc bitrate={0} speed-preset=veryfast key-int-max=50 bframes=0", kbps);
				if (f == "openh264enc")
					return string.Format ("openh264enc bitrate={0}", bps);
				if (f == "mfh264enc")
					return string.Format ("mfh264enc bitrate={0}", kbps);
				break;
			case VideoEncoderType.VP8:
				if (Gst.HasElement ("vp8enc"))
					return string.Format ("vp8enc target-bitrate={0} deadline=1 cpu-used=4", bps);
				break;
			case VideoEncoderType.Mpeg4:
			case VideoEncoderType.Xvid:
				if (Gst.HasElement ("avenc_mpeg4"))
					return string.Format ("avenc_mpeg4 bitrate={0}", bps);
				break;
			case VideoEncoderType.Mpeg2:
				if (Gst.HasElement ("avenc_mpeg2video"))
					return string.Format ("avenc_mpeg2video bitrate={0}", bps);
				break;
			case VideoEncoderType.Theora:
				if (Gst.HasElement ("theoraenc"))
					return string.Format ("theoraenc bitrate={0}", kbps);
				break;
			}
			throw new GstException (Catalog.GetString ("Video encoder not available: ") + type);
		}

		public static string Audio (AudioEncoderType type, uint kbps)
		{
			uint bps = Math.Max (32u, kbps) * 1000;
			switch (type) {
			case AudioEncoderType.Aac:
				if (Gst.HasElement ("avenc_aac"))
					return string.Format ("avenc_aac bitrate={0}", bps);
				if (Gst.HasElement ("voaacenc"))
					return string.Format ("voaacenc bitrate={0}", bps);
				if (Gst.HasElement ("mfaacenc"))
					return string.Format ("mfaacenc bitrate={0}", bps);
				break;
			case AudioEncoderType.Mp3:
				if (Gst.HasElement ("lamemp3enc"))
					return string.Format ("lamemp3enc target=bitrate bitrate={0} cbr=true", Math.Max (32u, kbps));
				break;
			case AudioEncoderType.Vorbis:
				if (Gst.HasElement ("vorbisenc"))
					return string.Format ("vorbisenc bitrate={0}", bps);
				break;
			}
			throw new GstException (Catalog.GetString ("Audio encoder not available: ") + type);
		}

		/// <summary>Parser necesario antes del muxer final al concatenar fragmentos.</summary>
		public static string Parser (VideoEncoderType type)
		{
			switch (type) {
			case VideoEncoderType.H264:
				return "h264parse ! ";
			case VideoEncoderType.Mpeg4:
			case VideoEncoderType.Xvid:
				return "mpeg4videoparse ! ";
			case VideoEncoderType.Mpeg2:
				return "mpegvideoparse ! ";
			default:
				return "";
			}
		}

		public static string AudioParser (AudioEncoderType type)
		{
			switch (type) {
			case AudioEncoderType.Aac:
				return "aacparse ! ";
			case AudioEncoderType.Mp3:
				return "mpegaudioparse ! ";
			default:
				return "";
			}
		}

		public static string Muxer (VideoMuxerType type)
		{
			switch (type) {
			case VideoMuxerType.Mp4:
				return "mp4mux faststart=true";
			case VideoMuxerType.Matroska:
				return "matroskamux";
			case VideoMuxerType.WebM:
				return "webmmux";
			case VideoMuxerType.Avi:
				return "avimux";
			case VideoMuxerType.Ogg:
				return "oggmux";
			case VideoMuxerType.MpegPS:
				return "mpegpsmux";
			}
			throw new GstException ("Unknown muxer " + type);
		}
	}
}
