//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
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
	/// Cambia el contenedor de un vídeo sin recodificar (p. ej. MPEG-TS/PS de cámaras,
	/// FLV o ASF a Matroska), para tener búsquedas precisas. Igual que gst-remuxer.c del
	/// original: cada flujo que aparece se enlaza a su parser y al muxer de salida.
	/// </summary>
	public class GstRemuxer : IRemuxer, IDisposable
	{
		public event ErrorHandler Error;
		public event ProgressHandler Progress;

		readonly string input;
		readonly string output;
		readonly VideoMuxerType muxerType;
		Thread worker;
		volatile bool cancelled;
		IntPtr pipeline;
		IntPtr muxer;
		GCHandle self;
		int linkedStreams;

		// Delegado estático: GStreamer lo invoca desde sus hilos; no debe recolectarse.
		static readonly Native.PadAddedCallback padAdded = OnPadAdded;

		public GstRemuxer (string inputFile, string outputFile, VideoMuxerType muxer)
		{
			Gst.Init ();
			input = inputFile;
			output = outputFile;
			muxerType = muxer;
		}

		public bool Running {
			get {
				return worker != null && worker.IsAlive;
			}
		}

		public void Start ()
		{
			if (Running)
				throw new InvalidOperationException ("Already running");
			cancelled = false;
			worker = new Thread (Run) { IsBackground = true, Name = "gst-remuxer" };
			worker.Start ();
		}

		public void Cancel ()
		{
			cancelled = true;
			worker?.Join (10000);
		}

		public bool Wait (TimeSpan timeout)
		{
			return worker == null || worker.Join (timeout);
		}

		void Run ()
		{
			try {
				Progress?.Invoke ((float)EditorState.START);
				Remux ();
				if (cancelled) {
					TryDelete ();
					Progress?.Invoke ((float)EditorState.CANCELED);
				} else {
					Progress?.Invoke ((float)EditorState.FINISHED);
				}
			} catch (Exception ex) {
				Log.Exception (ex);
				TryDelete ();
				Error?.Invoke (this, ex.Message);
				Progress?.Invoke ((float)EditorState.ERROR);
			}
		}

		void Remux ()
		{
			IntPtr error;
			pipeline = Native.gst_parse_launch (string.Format (
				"filesrc name=in ! parsebin name=p {0} name=mux ! filesink name=out", Encoders.Muxer (muxerType)), out error);
			Gst.ThrowIfError (error, "Remux pipeline");
			self = GCHandle.Alloc (this);
			try {
				Set ("in", "location", input);
				Set ("out", "location", output);
				muxer = Native.gst_bin_get_by_name (pipeline, "mux");
				IntPtr parse = Native.gst_bin_get_by_name (pipeline, "p");
				Native.g_signal_connect_data (parse, "pad-added", padAdded, GCHandle.ToIntPtr (self), IntPtr.Zero, 0);
				Native.gst_object_unref (parse);

				IntPtr bus = Native.gst_element_get_bus (pipeline);
				try {
					Native.gst_element_set_state (pipeline, GstState.Playing);
					long duration = 0;
					while (!cancelled) {
						IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 200UL * 1000000UL,
							             GstMessageType.Eos | GstMessageType.Error);
						if (msg == IntPtr.Zero) {
							long pos;
							if (duration <= 0)
								Native.gst_element_query_duration (pipeline, GstFormat.Time, out duration);
							if (duration > 0 && Native.gst_element_query_position (pipeline, GstFormat.Time, out pos))
								Progress?.Invoke (Math.Min (0.99f, (float)pos / duration));
							continue;
						}
						try {
							if (Gst.MessageType (msg) == GstMessageType.Error)
								throw new GstException (Gst.ParseError (msg).Message);
							break;
						} finally {
							Native.gst_mini_object_unref (msg);
						}
					}
				} finally {
					Native.gst_object_unref (bus);
				}
				if (!cancelled && linkedStreams == 0)
					throw new GstException (Catalog.GetString ("No streams could be remuxed"));
			} finally {
				Native.gst_element_set_state (pipeline, GstState.Null);
				if (muxer != IntPtr.Zero)
					Native.gst_object_unref (muxer);
				Native.gst_object_unref (pipeline);
				muxer = pipeline = IntPtr.Zero;
				self.Free ();
			}
		}

		/// <summary>Parser adecuado para cada flujo comprimido; null si no se admite.</summary>
		internal static string BranchFor (string mediaType, int mpegVersion)
		{
			switch (mediaType) {
			case "video/x-h264":
				return "queue ! h264parse";
			case "video/x-h265":
				return "queue ! h265parse";
			case "video/mpeg":
				return mpegVersion == 4 ? "queue ! mpeg4videoparse" : "queue ! mpegvideoparse";
			case "audio/mpeg":
				return mpegVersion == 1 ? "queue ! mpegaudioparse" : "queue ! aacparse";
			case "audio/x-ac3":
				return "queue ! ac3parse";
			case "video/x-vp8":
			case "video/x-vp9":
			case "audio/x-vorbis":
			case "audio/x-opus":
				return "queue";
			}
			return null;
		}

		static void OnPadAdded (IntPtr element, IntPtr pad, IntPtr data)
		{
			GstRemuxer r = (GstRemuxer)GCHandle.FromIntPtr (data).Target;
			try {
				r.LinkStream (pad);
			} catch (Exception ex) {
				Log.Exception (ex);
			}
		}

		void LinkStream (IntPtr pad)
		{
			IntPtr caps = Native.gst_pad_query_caps (pad, IntPtr.Zero);
			string type;
			int version = 0;
			try {
				IntPtr s = Native.gst_caps_get_structure (caps, 0);
				type = Marshal.PtrToStringUTF8 (Native.gst_structure_get_name (s));
				Native.gst_structure_get_int (s, "mpegversion", out version);
			} finally {
				Native.gst_mini_object_unref (caps);
			}
			string branch = BranchFor (type, version);
			IntPtr bin;
			IntPtr error;
			if (branch == null) {
				// Flujos no admitidos (subtítulos, datos...): se descartan.
				Log.Warning ("Remuxer: ignoring stream " + type);
				bin = Native.gst_parse_bin_from_description ("fakesink sync=false", true, out error);
			} else {
				bin = Native.gst_parse_bin_from_description (branch, true, out error);
			}
			Gst.ThrowIfError (error, "Remux branch");
			Native.gst_bin_add (pipeline, bin);
			if (branch != null && !Native.gst_element_link (bin, muxer))
				throw new GstException ("Stream not supported by the output container: " + type);
			Native.gst_element_sync_state_with_parent (bin);
			IntPtr sink = Native.gst_element_get_static_pad (bin, "sink");
			int ret = Native.gst_pad_link (pad, sink);
			Native.gst_object_unref (sink);
			if (ret != 0)
				throw new GstException ("Could not link stream " + type);
			if (branch != null)
				Interlocked.Increment (ref linkedStreams);
		}

		void Set (string element, string prop, string value)
		{
			IntPtr e = Native.gst_bin_get_by_name (pipeline, element);
			Native.gst_util_set_object_arg (e, prop, value);
			Native.gst_object_unref (e);
		}

		void TryDelete ()
		{
			try {
				if (File.Exists (output))
					File.Delete (output);
			} catch {
			}
		}

		public void Dispose ()
		{
			if (Running)
				Cancel ();
		}
	}
}
