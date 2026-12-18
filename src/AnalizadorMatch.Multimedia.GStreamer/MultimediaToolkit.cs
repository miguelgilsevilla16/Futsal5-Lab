//
//  Copyright (C) 2010 Andoni Morales Alastruey
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 2 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.IO;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Interfaces.Multimedia;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Multimedia.GStreamer.Interop;

namespace AnalizadorMatch.Multimedia.GStreamer
{
	/// <summary>
	/// Punto de entrada del motor multimedia para los servicios (equivale a
	/// MultimediaFactory del original). La captura en directo y el reproductor
	/// multicámara se implementan en la fase 4: hasta entonces lo indican con
	/// una excepción explícita en vez de fingir que funcionan.
	/// </summary>
	public class MultimediaToolkit : IMultimediaToolkit
	{
		// Contenedores que el original remultiplexaba para tener búsquedas precisas.
		static readonly string[] remuxContainers = {
			"MPEG-1 System Stream", "MPEG-2 System Stream", "MPEG-2 Transport Stream",
			"Flash", "Advanced Streaming Format (ASF)"
		};

		readonly Registry registry;

		public MultimediaToolkit ()
		{
			Gst.Init ();
			registry = new Registry ("Multimedia backend");
			Register<IPlayer, GstPlayer> (0);
			Register<IFramesCapturer, GstFramesCapturer> (0);
			Register<IVideoConverter, GstVideoEditor> (0);
			Register<IVideoEditor, GstVideoEditor> (0);
			Register<IDiscoverer, GstDiscoverer> (0);
		}

		public void Register<I, C> (int priority)
		{
			registry.Register<I, C> (priority);
		}

		public IPlayer GetPlayer ()
		{
			return registry.Retrieve<IPlayer> ();
		}

		public IMultiPlayer GetMultiPlayer ()
		{
			throw new NotSupportedException (Catalog.GetString ("Multi-camera playback is not available yet"));
		}

		public IVideoEditor GetVideoEditor ()
		{
			return registry.Retrieve<IVideoEditor> ();
		}

		public IVideoConverter GetVideoConverter (string filename)
		{
			return registry.Retrieve<IVideoConverter> ();
		}

		public IFramesCapturer GetFramesCapturer ()
		{
			return registry.Retrieve<IFramesCapturer> ();
		}

		public IRemuxer GetRemuxer (MediaFile inputFile, string outputFile, VideoMuxerType muxer)
		{
			return new GstRemuxer (inputFile.FilePath, outputFile, muxer);
		}

		public ICapturer GetCapturer ()
		{
			throw new NotSupportedException (Catalog.GetString ("Live capture is not available yet"));
		}

		public MediaFile DiscoverFile (string path, bool takeScreenshot = true)
		{
			return registry.Retrieve<IDiscoverer> ().DiscoverFile (path, takeScreenshot);
		}

		/// <summary>Sin captura en directo todavía: no hay dispositivos que ofrecer.</summary>
		public List<Device> VideoDevices {
			get {
				return new List<Device> ();
			}
		}

		public bool FileNeedsRemux (MediaFile file)
		{
			return file != null && Array.IndexOf (remuxContainers, file.Container) >= 0;
		}

		/// <summary>
		/// Remultiplexa a Matroska junto al original (síncrono). Devuelve la ruta nueva,
		/// o null si falla.
		/// </summary>
		public string RemuxFile (MediaFile file, object parent)
		{
			string output = Path.ChangeExtension (file.FilePath, null) + "-remux.mkv";
			GstRemuxer remuxer = new GstRemuxer (file.FilePath, output, VideoMuxerType.Matroska);
			string error = null;
			remuxer.Error += (s, m) => error = m;
			remuxer.Start ();
			remuxer.Wait (TimeSpan.FromHours (2));
			if (error != null || !File.Exists (output)) {
				Log.Error ("Remux failed: " + error);
				return null;
			}
			return output;
		}
	}
}
