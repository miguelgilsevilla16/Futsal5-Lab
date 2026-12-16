//
//  Copyright (C) 2010 Andoni Morales Alastruey
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 2 of the License, or
//  (at your option) any later version.
//
//  Reproductor sobre playbin (GStreamer 1.x). Reproduce la semántica de
//  lgm-video-player.c (libcesarplayer) del Programa A: búsquedas con flush
//  (precisas o a fotograma clave), velocidad aplicada como búsqueda desde la
//  posición actual, avance de un fotograma con un evento «step» y retroceso de
//  un fotograma buscando a posición - 1/fps.
//
using System;
using System.Threading;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Handlers;
using AnalizadorMatch.Core.Interfaces.Multimedia;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Multimedia.GStreamer.Interop;

namespace AnalizadorMatch.Multimedia.GStreamer
{
	public class GstPlayer : IPlayer
	{
		static readonly TimeSpan SyncTimeout = TimeSpan.FromSeconds (5);

		public event ErrorHandler Error;
		public event EosHandler Eos;
		public event StateChangeHandler StateChange;
		public event ReadyToSeekHandler ReadyToSeek;

		readonly string videoSinkDescription;
		readonly string audioSinkDescription;
		readonly object sync = new object ();

		IntPtr pipeline;
		IntPtr videoSink;
		IntPtr windowHandle;
		Thread busThread;
		volatile bool busRunning;
		volatile bool readyToSeek;
		bool playing;
		double rate = 1;
		double volume = 1;
		string uri;
		MediaFile file;
		GstFramesCapturer framesCapturer;
		bool disposed;

		/// <summary>
		/// Crea un reproductor. Los sumideros son configurables para pruebas o
		/// entornos sin pantalla/audio (p. ej. "fakesink sync=true").
		/// </summary>
		public GstPlayer () : this (null, null)
		{
		}

		public GstPlayer (string videoSink, string audioSink = null)
		{
			Gst.Init ();
			videoSinkDescription = videoSink;
			audioSinkDescription = audioSink;
		}

		#region IPlayback

		public Time StreamLength {
			get {
				long duration;
				if (pipeline != IntPtr.Zero && Native.gst_element_query_duration (pipeline, GstFormat.Time, out duration) &&
				    duration >= 0)
					return new Time { NSeconds = duration };
				return file != null ? file.Duration : new Time (0);
			}
		}

		public Time CurrentTime {
			get {
				long pos;
				if (pipeline != IntPtr.Zero && Native.gst_element_query_position (pipeline, GstFormat.Time, out pos) &&
				    pos >= 0)
					return new Time { NSeconds = pos } - Offset;
				return new Time (0);
			}
		}

		Time Offset {
			get {
				return file != null && file.Offset != null ? file.Offset : new Time (0);
			}
		}

		public double Volume {
			get {
				return volume;
			}
			set {
				volume = Math.Max (0, Math.Min (1, value));
				if (pipeline != IntPtr.Zero)
					Gst.SetDoubleProperty (pipeline, "volume", volume);
			}
		}

		public bool Playing {
			get {
				return playing;
			}
		}

		public double Rate {
			get {
				return rate;
			}
			set {
				if (value <= 0)
					throw new ArgumentOutOfRangeException (nameof (value), "Rate must be positive");
				rate = value;
				if (pipeline != IntPtr.Zero && readyToSeek) {
					// Igual que lgm_video_player_set_rate: búsqueda precisa a la posición actual.
					SeekAbsolute (CurrentTime + Offset, true, false);
				}
			}
		}

		public void Play ()
		{
			if (pipeline == IntPtr.Zero)
				return;
			Native.gst_element_set_state (pipeline, GstState.Playing);
			SetPlaying (true);
		}

		public void Pause ()
		{
			if (pipeline == IntPtr.Zero)
				return;
			Native.gst_element_set_state (pipeline, GstState.Paused);
			SetPlaying (false);
		}

		public void Stop ()
		{
			if (pipeline == IntPtr.Zero)
				return;
			Pause ();
			Seek (new Time (0), true, false);
		}

		public bool Seek (Time time, bool accurate = false, bool synchronous = false)
		{
			return SeekAbsolute (time + Offset, accurate, synchronous);
		}

		bool SeekAbsolute (Time absolute, bool accurate, bool synchronous)
		{
			if (pipeline == IntPtr.Zero)
				return false;
			GstSeekFlags flags = GstSeekFlags.Flush | (accurate ? GstSeekFlags.Accurate : GstSeekFlags.KeyUnit);
			long ns = Math.Max (0, absolute.NSeconds);
			bool ret = Native.gst_element_seek (pipeline, rate, GstFormat.Time, flags,
				           GstSeekType.Set, ns, GstSeekType.None, -1);
			if (ret && synchronous)
				Gst.WaitState (pipeline, SyncTimeout);
			return ret;
		}

		public bool SeekToNextFrame ()
		{
			if (pipeline == IntPtr.Zero)
				return false;
			if (playing)
				Pause ();
			Gst.WaitState (pipeline, SyncTimeout);
			bool ret = Native.gst_element_send_event (pipeline,
				           Native.gst_event_new_step (GstFormat.Buffers, 1, 1.0, true, false));
			Gst.WaitState (pipeline, SyncTimeout);
			return ret;
		}

		public bool SeekToPreviousFrame ()
		{
			if (pipeline == IntPtr.Zero)
				return false;
			if (playing)
				Pause ();
			Gst.WaitState (pipeline, SyncTimeout);
			int fps = FramesPerSecond ();
			Time pos = CurrentTime + Offset;
			Time target = new Time { NSeconds = Math.Max (0, pos.NSeconds - 1000000000L / fps) };
			return SeekAbsolute (target, true, true);
		}

		public void Expose ()
		{
			if (videoSink != IntPtr.Zero && windowHandle != IntPtr.Zero)
				Native.gst_video_overlay_expose (videoSink);
		}

		#endregion

		#region IPlayer

		public IntPtr WindowHandle {
			set {
				windowHandle = value;
				if (videoSink != IntPtr.Zero && value != IntPtr.Zero)
					Native.gst_video_overlay_set_window_handle (videoSink, value);
			}
		}

		public bool Open (string mrl)
		{
			return OpenUri (mrl, null);
		}

		public bool Open (MediaFile mf)
		{
			return OpenUri (mf.FilePath, mf);
		}

		bool OpenUri (string path, MediaFile mf)
		{
			Close ();
			file = mf;
			uri = Gst.ToUri (path);

			pipeline = Native.gst_element_factory_make ("playbin", "player");
			if (pipeline == IntPtr.Zero)
				throw new GstException ("playbin is not available");
			Native.g_object_ref_sink (pipeline);
			Native.gst_util_set_object_arg (pipeline, "uri", uri);
			// Sin subtítulos ni visualizaciones: solo vídeo y audio.
			Native.gst_util_set_object_arg (pipeline, "flags", "video+audio+soft-volume");
			Gst.SetDoubleProperty (pipeline, "volume", volume);

			videoSink = CreateVideoSink ();
			if (videoSink != IntPtr.Zero)
				Gst.SetObjectProperty (pipeline, "video-sink", videoSink);
			if (audioSinkDescription != null) {
				IntPtr asink = ParseBin (audioSinkDescription);
				Gst.SetObjectProperty (pipeline, "audio-sink", asink);
			}

			readyToSeek = false;
			busRunning = true;
			busThread = new Thread (BusLoop) { IsBackground = true, Name = "gst-player-bus" };
			busThread.Start (pipeline);

			if (Native.gst_element_set_state (pipeline, GstState.Paused) == GstStateChangeReturn.Failure)
				return false;
			return true;
		}

		IntPtr CreateVideoSink ()
		{
			IntPtr sink;
			if (videoSinkDescription != null) {
				sink = ParseBin (videoSinkDescription);
			} else {
				string factory = OperatingSystem.IsWindows () ? "d3d11videosink" : "glimagesink";
				sink = Native.gst_element_factory_make (factory, "video-sink");
				if (sink == IntPtr.Zero)
					sink = Native.gst_element_factory_make ("autovideosink", "video-sink");
			}
			if (sink == IntPtr.Zero)
				return IntPtr.Zero;
			// Referencia propia para seguir usando el sumidero (ventana, expose).
			Native.g_object_ref_sink (sink);
			if (windowHandle != IntPtr.Zero)
				Native.gst_video_overlay_set_window_handle (sink, windowHandle);
			return sink;
		}

		static IntPtr ParseBin (string description)
		{
			IntPtr error;
			IntPtr bin = Native.gst_parse_bin_from_description (description, true, out error);
			Gst.ThrowIfError (error, "Invalid sink description");
			return bin;
		}

		public void Close ()
		{
			busRunning = false;
			if (busThread != null) {
				busThread.Join (2000);
				busThread = null;
			}
			if (framesCapturer != null) {
				framesCapturer.Dispose ();
				framesCapturer = null;
			}
			if (pipeline != IntPtr.Zero) {
				Native.gst_element_set_state (pipeline, GstState.Null);
				Native.gst_object_unref (pipeline);
				pipeline = IntPtr.Zero;
			}
			if (videoSink != IntPtr.Zero) {
				Native.gst_object_unref (videoSink);
				videoSink = IntPtr.Zero;
			}
			readyToSeek = false;
			lock (sync) {
				playing = false;
			}
		}

		/// <summary>
		/// Fotograma actual en alta calidad. Se extrae con un capturador independiente
		/// sobre el mismo fichero para no depender del sumidero de vídeo en uso.
		/// </summary>
		public Image GetCurrentFrame (int width = -1, int height = -1)
		{
			if (uri == null)
				return null;
			if (framesCapturer == null) {
				framesCapturer = new GstFramesCapturer ();
				if (!framesCapturer.Open (uri)) {
					framesCapturer.Dispose ();
					framesCapturer = null;
					return null;
				}
			}
			return framesCapturer.GetFrame (CurrentTime + Offset, true, width, height);
		}

		#endregion

		int FramesPerSecond ()
		{
			int fps = 0;
			if (videoSink != IntPtr.Zero) {
				IntPtr pad = Native.gst_element_get_static_pad (videoSink, "sink");
				if (pad != IntPtr.Zero) {
					IntPtr caps = Native.gst_pad_get_current_caps (pad);
					if (caps != IntPtr.Zero) {
						int n, d;
						if (Native.gst_structure_get_fraction (Native.gst_caps_get_structure (caps, 0), "framerate", out n, out d) &&
						    n > 0 && d > 0) {
							// Redondeo al entero más cercano, como el original
							fps = (n + d / 2) / d;
						}
						Native.gst_mini_object_unref (caps);
					}
					Native.gst_object_unref (pad);
				}
			}
			if (fps <= 0 && file != null)
				fps = file.Fps;
			return fps > 0 ? fps : 25;
		}

		void SetPlaying (bool value)
		{
			bool changed;
			lock (sync) {
				changed = playing != value;
				playing = value;
			}
			if (changed && StateChange != null)
				StateChange (this, value);
		}

		void BusLoop (object state)
		{
			IntPtr pipe = (IntPtr)state;
			IntPtr bus = Native.gst_element_get_bus (pipe);
			const GstMessageType filter = GstMessageType.Eos | GstMessageType.Error | GstMessageType.AsyncDone;
			try {
				while (busRunning) {
					IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 100UL * 1000000UL, filter);
					if (msg == IntPtr.Zero)
						continue;
					try {
						HandleMessage (msg);
					} catch (Exception ex) {
						Log.Exception (ex);
					} finally {
						Native.gst_mini_object_unref (msg);
					}
				}
			} finally {
				Native.gst_object_unref (bus);
			}
		}

		void HandleMessage (IntPtr msg)
		{
			switch (Gst.MessageType (msg)) {
			case GstMessageType.AsyncDone:
				if (!readyToSeek) {
					readyToSeek = true;
					if (ReadyToSeek != null)
						ReadyToSeek (this);
				}
				break;
			case GstMessageType.Eos:
				SetPlaying (false);
				if (Eos != null)
					Eos (this);
				break;
			case GstMessageType.Error:
				GstException ex = Gst.ParseError (msg);
				Log.Error ("Player error: " + ex.Message + " " + ex.DebugInfo);
				if (pipeline != IntPtr.Zero)
					Native.gst_element_set_state (pipeline, GstState.Paused);
				SetPlaying (false);
				if (Error != null)
					Error (this, ex.Message);
				break;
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
	}
}
