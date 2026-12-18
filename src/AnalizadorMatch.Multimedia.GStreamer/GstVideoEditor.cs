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
using System.Runtime.InteropServices;
using System.Threading;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Handlers;
using AnalizadorMatch.Core.Interfaces.Multimedia;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Multimedia.GStreamer.Interop;

namespace AnalizadorMatch.Multimedia.GStreamer
{
	/// <summary>
	/// Renderiza una lista de segmentos (clips de vídeo con velocidad, región de interés
	/// y título, e imágenes fijas) en un único fichero.
	///
	/// Cada segmento se codifica primero en un fragmento Matroska con el mismo formato
	/// (resolución, fps, códecs) y luego se concatenan sin recodificar. Video y audio de
	/// cada fragmento tienen exactamente la misma duración (N fotogramas), lo que evita
	/// desincronización acumulada al concatenar. El audio original solo se conserva a
	/// velocidad 1×; a otras velocidades, o sin audio, se inserta silencio.
	///
	/// Seguridad: las descripciones de pipeline solo llevan valores numéricos y nombres
	/// de elemento. Rutas y títulos se asignan como propiedades tras construirlo.
	/// </summary>
	public class GstVideoEditor : IVideoEditor, IVideoConverter, IDisposable
	{
		const int AUDIO_RATE = 48000;

		class Segment
		{
			public string Path;
			public long Start;
			public long Duration;
			public double Rate;
			public string Title;
			public bool HasAudio;
			public Area Roi;
			public bool IsImage;
		}

		public event ProgressHandler Progress;
		public event ErrorHandler Error;

		readonly List<Segment> segments = new List<Segment> ();
		readonly Dictionary<string, MediaFile> mediaInfo = new Dictionary<string, MediaFile> ();
		EncodingSettings settings;
		string tempDir;
		Thread worker;
		volatile bool cancelled;

		public GstVideoEditor ()
		{
			Gst.Init ();
		}

		public EncodingSettings EncodingSettings {
			set {
				settings = value;
			}
		}

		public string TempDir {
			set {
				tempDir = value;
			}
		}

		/// <summary>
		/// Indica si hay un renderizado en curso. El progreso se notifica de 0 a 1;
		/// al terminar: 1 (FINISHED), cancelado: -1 (CANCELED), error: -2 (ERROR).
		/// </summary>
		public bool Running {
			get {
				return worker != null && worker.IsAlive;
			}
		}

		public void AddSegment (string filePath, long start, long duration, double rate, string title,
		                        bool hasAudio, Area roi)
		{
			if (duration <= 0)
				return;
			segments.Add (new Segment {
				Path = filePath, Start = Math.Max (0, start), Duration = duration,
				Rate = rate > 0 ? rate : 1, Title = title, HasAudio = hasAudio, Roi = roi
			});
		}

		public void AddImageSegment (string filePath, long start, long duration, string title, Area roi)
		{
			if (duration <= 0)
				return;
			segments.Add (new Segment {
				Path = filePath, Start = 0, Duration = duration, Rate = 1,
				Title = title, HasAudio = false, Roi = roi, IsImage = true
			});
		}

		/// <summary>Conversor: cada fichero entero es un segmento a velocidad normal.</summary>
		public void AddFile (string filename, long duration, uint width, uint height, double par)
		{
			segments.Add (new Segment {
				Path = filename, Start = 0, Duration = duration, Rate = 1,
				Title = null, HasAudio = true, Roi = new Area ()
			});
		}

		public void ClearList ()
		{
			segments.Clear ();
		}

		public void Start ()
		{
			if (Running)
				throw new InvalidOperationException ("Already running");
			if (segments.Count == 0)
				throw new InvalidOperationException ("Nothing to render");
			if (string.IsNullOrEmpty (settings.OutputFile) || settings.EncodingProfile == null)
				throw new InvalidOperationException ("Encoding settings not set");
			cancelled = false;
			worker = new Thread (Run) { IsBackground = true, Name = "gst-video-editor" };
			worker.Start (new List<Segment> (segments));
		}

		public void Cancel ()
		{
			cancelled = true;
			worker?.Join (10000);
		}

		/// <summary>Espera a que termine (para pruebas y uso síncrono).</summary>
		public bool Wait (TimeSpan timeout)
		{
			return worker == null || worker.Join (timeout);
		}

		void Run (object state)
		{
			List<Segment> list = (List<Segment>)state;
			string dir = Path.Combine (string.IsNullOrEmpty (tempDir) ? Path.GetTempPath () : tempDir,
				             "am-render-" + Guid.NewGuid ().ToString ("N"));
			Directory.CreateDirectory (dir);
			try {
				Emit ((float)EditorState.START);
				uint width, height;
				OutputSize (list, out width, out height);
				List<Chunk> chunks = new List<Chunk> ();
				for (int i = 0; i < list.Count; i++) {
					string chunk = Path.Combine (dir, i + ".mkv");
					bool hasAudio = RenderChunk (list [i], chunk, width, height);
					if (cancelled)
						break;
					chunks.Add (new Chunk { Path = chunk, HasAudio = hasAudio, VideoNs = VideoEnd (chunk) });
					Emit ((float)(i + 1) / (list.Count + 1));
				}
				if (!cancelled)
					Concat (chunks, settings.OutputFile);
				if (cancelled) {
					TryDelete (settings.OutputFile);
					Emit ((float)EditorState.CANCELED);
				} else {
					Emit ((float)EditorState.FINISHED);
				}
			} catch (Exception ex) {
				Log.Exception (ex);
				TryDelete (settings.OutputFile);
				Error?.Invoke (this, ex.Message);
				Emit ((float)EditorState.ERROR);
			} finally {
				try {
					// AM_KEEP_TEMP=1 conserva los fragmentos para diagnóstico
					if (Environment.GetEnvironmentVariable ("AM_KEEP_TEMP") != "1")
						Directory.Delete (dir, true);
				} catch {
				}
			}
		}

		void Emit (float p)
		{
			Progress?.Invoke (p);
		}

		static void TryDelete (string f)
		{
			try {
				if (f != null && File.Exists (f))
					File.Delete (f);
			} catch {
			}
		}

		MediaFile Info (string path)
		{
			MediaFile mf;
			if (!mediaInfo.TryGetValue (path, out mf)) {
				mf = new GstDiscoverer ().DiscoverFile (path, false);
				mediaInfo [path] = mf;
			}
			return mf;
		}

		void OutputSize (List<Segment> list, out uint width, out uint height)
		{
			width = settings.VideoStandard != null ? settings.VideoStandard.Width : 0;
			height = settings.VideoStandard != null ? settings.VideoStandard.Height : 0;
			if (width == 0 || height == 0) {
				// Estándar «original»: tamaño del primer vídeo, en píxel cuadrado
				Segment first = list.Find (s => !s.IsImage) ?? list [0];
				MediaFile mf = Info (first.Path);
				height = mf.VideoHeight;
				width = (uint)Math.Round (mf.VideoWidth * (mf.Par > 0 ? mf.Par : 1));
			}
			// Los códecs exigen dimensiones pares
			width = Math.Max (2, width & ~1u);
			height = Math.Max (2, height & ~1u);
		}

		int FpsN {
			get {
				return settings.Framerate_n > 0 ? (int)settings.Framerate_n : 25;
			}
		}

		int FpsD {
			get {
				return settings.Framerate_d > 0 ? (int)settings.Framerate_d : 1;
			}
		}

		string VideoTail (uint width, uint height)
		{
			EncodingQuality q = settings.EncodingQuality ?? EncodingQualities.Medium;
			return string.Format (
				"videoscale add-borders=true ! videorate ! " +
				"video/x-raw,width={0},height={1},pixel-aspect-ratio=1/1,framerate={2}/{3} ! " +
				"textoverlay name=title valignment=top halignment=left shaded-background=true wait-text=false ! " +
				"videoconvert ! video/x-raw,format=I420 ! {4} ! queue ! mux. ",
				width, height,
				// Framerate fijo en todos los fragmentos: la cámara lenta ya estira la línea temporal al buscar.
				// Con fps distintos por fragmento (fps/rate), matroskamux rechaza el cambio de caps al concatenar.
				FpsN, FpsD, Encoders.Video (settings.EncodingProfile.VideoEncoder, q.VideoQuality));
		}

		string AudioEncoder ()
		{
			EncodingQuality q = settings.EncodingQuality ?? EncodingQualities.Medium;
			return Encoders.Audio (settings.EncodingProfile.AudioEncoder, q.AudioQuality);
		}

		class Chunk
		{
			public string Path;
			public bool HasAudio;
			public long VideoNs;
		}

		// Referencia estática al delegado: no debe recolectarse mientras GStreamer lo usa.
		static readonly System.Collections.Concurrent.ConcurrentDictionary<IntPtr, long> videoEnds =
			new System.Collections.Concurrent.ConcurrentDictionary<IntPtr, long> ();
		static readonly Native.PadProbeCallback trackEnd = (pad, info, data) => {
			// «data» es el GstBuffer; en él, pts está en 72 y duration en 88 (ABI 1.x x64)
			IntPtr buf = System.Runtime.InteropServices.Marshal.PtrToStructure<GstPadProbeInfo> (info).data;
			long pts = System.Runtime.InteropServices.Marshal.ReadInt64 (buf, 72);
			long dur = System.Runtime.InteropServices.Marshal.ReadInt64 (buf, 88);
			if (pts >= 0 && dur > 0)
				videoEnds.AddOrUpdate (pad, pts + dur, (k, v) => Math.Max (v, pts + dur));
			return Native.PROBE_OK;
		};

		/// <summary>Duración real de la pista de vídeo de un fragmento (sin decodificar).</summary>
		long VideoEnd (string chunk)
		{
			IntPtr error;
			IntPtr p = Native.gst_parse_launch ("filesrc name=in ! matroskademux name=d d.video_0 ! fakesink name=v sync=false", out error);
			Gst.ThrowIfError (error, "Probe pipeline");
			IntPtr pad = IntPtr.Zero;
			try {
				SetProp (p, "in", "location", chunk);
				IntPtr v = Native.gst_bin_get_by_name (p, "v");
				pad = Native.gst_element_get_static_pad (v, "sink");
				Native.gst_object_unref (v);
				videoEnds [pad] = 0;
				Native.gst_pad_add_probe (pad, 1 << 4, trackEnd, IntPtr.Zero, IntPtr.Zero);
				RunToEos (p, chunk);
				long end;
				videoEnds.TryRemove (pad, out end);
				return end;
			} finally {
				Native.gst_element_set_state (p, GstState.Null);
				if (pad != IntPtr.Zero)
					Native.gst_object_unref (pad);
				Native.gst_object_unref (p);
			}
		}

		/// <summary>Codifica un segmento; devuelve si el fragmento incluye audio original.</summary>
		bool RenderChunk (Segment s, string output, uint width, uint height)
		{
			// Número exacto de fotogramas de salida; el audio dura lo mismo.
			long outMs = (long)Math.Round (s.Duration / s.Rate);
			long frames = Math.Max (1, (long)Math.Round (outMs / 1000.0 * FpsN / FpsD));
			long segmentNs = frames * 1000000000L * FpsD / FpsN;
			// El indicador HasAudio puede no coincidir con el fichero real: se comprueba.
			bool sourceHasAudio = !s.IsImage && s.HasAudio && Info (s.Path).HasAudio;
			bool realAudio = sourceHasAudio && settings.EnableAudio && Math.Abs (s.Rate - 1) < 0.001;
			string audioCaps = string.Format ("audio/x-raw,format=S16LE,layout=interleaved,rate={0},channels=2", AUDIO_RATE);

			string desc;
			if (s.IsImage) {
				desc = string.Format ("filesrc name=in ! decodebin ! videoconvert ! videoscale ! " +
				"imagefreeze num-buffers={0} ! ", frames) + VideoTail (width, height);
			} else {
				desc = "uridecodebin name=in " +
				// La rama «seek» (tee → fakesink) permite buscar en el decodificador:
				// los muxers no aceptan eventos de búsqueda.
				"in. ! video/x-raw ! tee name=t t. ! queue ! fakesink name=seek sync=false " +
				"t. ! queue name=vq ! valve name=vv drop=true ! videoconvert ! videocrop name=crop ! " + VideoTail (width, height);
				if (!realAudio && sourceHasAudio)
					// El audio original no se usa (velocidad != 1 o audio desactivado): se descarta.
					desc += "in. ! audio/x-raw ! queue ! fakesink sync=false async=false ";
			}
			// Solo el audio original (a 1×) va en el fragmento, sin comprimir: se codifica una sola
			// vez al concatenar (sin acumular el relleno del codificador, ≈21 ms por fragmento en AAC).
			// Los fragmentos sin audio reciben al concatenar un silencio medido sobre la duración
			// real de su vídeo, para que audio y vídeo no se desplacen.
			if (realAudio) {
				desc += string.Format ("in. ! audio/x-raw ! queue name=aq ! valve name=av drop=true ! audioconvert ! " +
				"audioresample ! audiorate ! {0} ! queue ! mux. ", audioCaps);
			}
			desc += "matroskamux name=mux ! filesink name=out async=false";

			IntPtr error;
			if (Environment.GetEnvironmentVariable ("AM_DEBUG_PIPELINE") == "1")
				Console.Error.WriteLine ("PIPELINE: " + desc);
			IntPtr pipeline = Native.gst_parse_launch (desc, out error);
			Gst.ThrowIfError (error, "Rendering pipeline");
			try {
				SetProp (pipeline, "out", "location", output);
				if (s.IsImage) {
					SetProp (pipeline, "in", "location", s.Path);
				} else {
					SetProp (pipeline, "in", "uri", Gst.ToUri (s.Path));
					ApplyCrop (pipeline, s);
				}
				string text = settings.EnableTitle && !string.IsNullOrEmpty (s.Title) ? s.Title : "";
				SetProp (pipeline, "title", "text", text);
				SetProp (pipeline, "title", "font-desc", "Sans Bold " + Math.Max (8u, settings.TitleSize > 0 ? settings.TitleSize : 20u));

				if (!s.IsImage) {
					// Bloquea las ramas de codificación hasta haber buscado: si el muxer
					// recibiera datos anteriores a la búsqueda, el flush lo reiniciaría y el
					// fragmento quedaría corrupto.
					var blocks = new List<Tuple<IntPtr, CULong>> ();
					foreach (string q in realAudio ? new[] { "vq", "aq" } : new[] { "vq" })
						blocks.Add (Block (pipeline, q));
					Native.gst_element_set_state (pipeline, GstState.Paused);
					if (Gst.WaitState (pipeline, TimeSpan.FromSeconds (30)) == GstStateChangeReturn.Failure)
						ThrowBusError (pipeline, s.Path);
					long startNs = s.Start * Native.NSECOND_PER_MSECOND;
					long frameNs = 1000000000L * FpsD / FpsN;
					// Ventana de origen exacta: la salida dura N fotogramas.
					long stopNs = startNs + (long)Math.Round (segmentNs * s.Rate);
					IntPtr seekSink = Native.gst_bin_get_by_name (pipeline, "seek");
					bool seeked = Native.gst_element_seek (seekSink, s.Rate, GstFormat.Time,
						              GstSeekFlags.Flush | GstSeekFlags.Accurate, GstSeekType.Set, startNs, GstSeekType.Set, stopNs);
					Native.gst_object_unref (seekSink);
					if (!seeked)
						throw new GstException ("Seek failed: " + s.Path);
					Gst.WaitState (pipeline, TimeSpan.FromSeconds (30));
					// Las válvulas descartan cualquier dato previo a la búsqueda que hubiera
					// pasado; se abren antes de liberar el bloqueo, sin carrera.
					SetProp (pipeline, "vv", "drop", "false");
					if (realAudio)
						SetProp (pipeline, "av", "drop", "false");
					foreach (var b in blocks) {
						Native.gst_pad_remove_probe (b.Item1, b.Item2);
						Native.gst_object_unref (b.Item1);
					}
				}
				RunToEos (pipeline, s.Path);
				return realAudio;
			} finally {
				Native.gst_element_set_state (pipeline, GstState.Null);
				Native.gst_object_unref (pipeline);
			}
		}

		// Referencia estática: el delegado no debe ser recolectado mientras GStreamer lo use.
		static readonly Native.PadProbeCallback blockCallback = (pad, info, data) => Native.PROBE_OK;

		static Tuple<IntPtr, CULong> Block (IntPtr pipeline, string element)
		{
			IntPtr e = Native.gst_bin_get_by_name (pipeline, element);
			IntPtr pad = Native.gst_element_get_static_pad (e, "sink");
			Native.gst_object_unref (e);
			CULong id = Native.gst_pad_add_probe (pad, Native.PROBE_BLOCK_BUFFERS, blockCallback, IntPtr.Zero, IntPtr.Zero);
			return Tuple.Create (pad, id);
		}

		void ApplyCrop (IntPtr pipeline, Segment s)
		{
			if (s.Roi == null || s.Roi.Empty)
				return;
			MediaFile mf = Info (s.Path);
			int left = (int)Math.Max (0, s.Roi.Start.X);
			int top = (int)Math.Max (0, s.Roi.Start.Y);
			int right = (int)Math.Max (0, mf.VideoWidth - s.Roi.Start.X - s.Roi.Width);
			int bottom = (int)Math.Max (0, mf.VideoHeight - s.Roi.Start.Y - s.Roi.Height);
			SetProp (pipeline, "crop", "left", left.ToString ());
			SetProp (pipeline, "crop", "top", top.ToString ());
			SetProp (pipeline, "crop", "right", right.ToString ());
			SetProp (pipeline, "crop", "bottom", bottom.ToString ());
		}

		void Concat (List<Chunk> chunks, string output)
		{
			EncodingProfile p = settings.EncodingProfile;
			var sb = new System.Text.StringBuilder ();
			sb.AppendFormat ("concat name=cv ! queue ! {0}mux. ", Encoders.Parser (p.VideoEncoder));
			sb.AppendFormat ("concat name=ca ! queue ! audioconvert ! audioresample ! {0} ! queue ! mux. ", AudioEncoder ());
			sb.AppendFormat ("{0} name=mux ! filesink name=out ", Encoders.Muxer (p.Muxer));
			for (int i = 0; i < chunks.Count; i++) {
				sb.AppendFormat ("filesrc name=f{0} ! matroskademux name=d{0} d{0}.video_0 ! queue ! cv. ", i);
				if (chunks [i].HasAudio) {
					// El audio de cada fragmento va codificado: hay que decodificarlo antes de concat, o el pipeline se bloquea
					sb.AppendFormat ("d{0}.audio_0 ! queue ! decodebin ! audioconvert ! audioresample ! ca. ", i);
				} else {
					long samples = Math.Max (1, (long)Math.Round (chunks [i].VideoNs * (double)AUDIO_RATE / 1e9));
					sb.AppendFormat ("audiotestsrc wave=silence num-buffers=1 samplesperbuffer={0} ! " +
					"audio/x-raw,format=S16LE,layout=interleaved,rate={1},channels=2 ! queue ! ca. ", samples, AUDIO_RATE);
				}
			}
			IntPtr error;
			IntPtr pipeline = Native.gst_parse_launch (sb.ToString (), out error);
			Gst.ThrowIfError (error, "Concat pipeline");
			try {
				SetProp (pipeline, "out", "location", output);
				for (int i = 0; i < chunks.Count; i++)
					SetProp (pipeline, "f" + i, "location", chunks [i].Path);
				RunToEos (pipeline, output);
			} finally {
				Native.gst_element_set_state (pipeline, GstState.Null);
				Native.gst_object_unref (pipeline);
			}
		}

		static void SetProp (IntPtr bin, string element, string prop, string value)
		{
			IntPtr e = Native.gst_bin_get_by_name (bin, element);
			if (e == IntPtr.Zero)
				throw new GstException ("Element not found: " + element);
			try {
				Native.gst_util_set_object_arg (e, prop, value);
			} finally {
				Native.gst_object_unref (e);
			}
		}

		void RunToEos (IntPtr pipeline, string what)
		{
			IntPtr bus = Native.gst_element_get_bus (pipeline);
			try {
				if (Native.gst_element_set_state (pipeline, GstState.Playing) == GstStateChangeReturn.Failure)
					ThrowBusError (pipeline, what);
				while (!cancelled) {
					IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 100UL * 1000000UL,
						             GstMessageType.Eos | GstMessageType.Error);
					if (msg == IntPtr.Zero)
						continue;
					try {
						if (Gst.MessageType (msg) == GstMessageType.Error)
							throw new GstException (what + ": " + Gst.ParseError (msg).Message);
						return;
					} finally {
						Native.gst_mini_object_unref (msg);
					}
				}
			} finally {
				Native.gst_object_unref (bus);
			}
		}

		static void ThrowBusError (IntPtr pipeline, string what)
		{
			IntPtr bus = Native.gst_element_get_bus (pipeline);
			try {
				IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 1000UL * 1000000UL, GstMessageType.Error);
				if (msg != IntPtr.Zero) {
					try {
						throw new GstException (what + ": " + Gst.ParseError (msg).Message);
					} finally {
						Native.gst_mini_object_unref (msg);
					}
				}
				throw new GstException (Catalog.GetString ("Could not process file: ") + what);
			} finally {
				Native.gst_object_unref (bus);
			}
		}

		public void Dispose ()
		{
			if (Running)
				Cancel ();
		}
	}
}
