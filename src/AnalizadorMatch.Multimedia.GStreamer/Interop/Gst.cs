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

namespace AnalizadorMatch.Multimedia.GStreamer.Interop
{
	/// <summary>
	/// Error de GStreamer con el mensaje del GError y la información de depuración.
	/// </summary>
	public class GstException : Exception
	{
		public GstException (string message, string debug = null) : base (message)
		{
			DebugInfo = debug;
		}

		public string DebugInfo { get; private set; }
	}

	/// <summary>Utilidades comunes sobre la API C.</summary>
	internal static class Gst
	{
		public static string CustomRuntimePath {
			get => Lib.CustomBinDir;
			set => Lib.CustomBinDir = value;
		}

		static readonly object initLock = new object ();
		static bool initialized;
		static int messageTypeOffset = -1;
		static int messageSrcOffset = -1;

		// Tamaño de GValue en x64: GType (8) + 2 uniones de 8 bytes.
		const int GVALUE_SIZE = 24;

		/// <summary>Inicializa GStreamer una sola vez por proceso.</summary>
		public static void Init ()
		{
			lock (initLock) {
				if (initialized)
					return;
				if (!Environment.Is64BitProcess)
					throw new PlatformNotSupportedException ("AnalizadorMatch requires a 64-bit process");
				Lib.RegisterResolver ();
				IntPtr error;
				if (OperatingSystem.IsWindows () && Lib.WindowsBinDir == null && Environment.GetEnvironmentVariable ("PATH")?.Contains ("gstreamer") != true)
					throw new GstException ("GStreamer 1.x (MSVC 64 bits) no está instalado o no se encuentra. Instálelo desde gstreamer.freedesktop.org");
				if (!Native.gst_init_check (IntPtr.Zero, IntPtr.Zero, out error))
					throw new GstException ("GStreamer could not be initialized: " + TakeError (error));
				messageTypeOffset = DetectMessageTypeOffset ();
				messageSrcOffset = DetectMessageSrcOffset ();
				initialized = true;
			}
		}

		public static string Version {
			get {
				Init ();
				return TakeString (Native.gst_version_string ());
			}
		}

		/// <summary>
		/// Comprueba en tiempo de ejecución dónde está el campo <c>type</c> de GstMessage
		/// (offset 64 en x64 según el ABI de 1.x) creando un mensaje EOS conocido.
		/// </summary>
		static int DetectMessageTypeOffset ()
		{
			IntPtr msg = Native.gst_message_new_eos (IntPtr.Zero);
			try {
				foreach (int offset in new[] { 64, 56, 72 }) {
					if ((uint)Marshal.ReadInt32 (msg, offset) == (uint)GstMessageType.Eos)
						return offset;
				}
				throw new GstException ("Unsupported GStreamer ABI (GstMessage layout)");
			} finally {
				Native.gst_mini_object_unref (msg);
			}
		}

		/// <summary>Localiza el campo <c>src</c> de GstMessage (offset 80 en x64).</summary>
		static int DetectMessageSrcOffset ()
		{
			IntPtr element = Native.gst_element_factory_make ("fakesink", null);
			if (element == IntPtr.Zero)
				throw new GstException ("GStreamer core elements are missing");
			Native.g_object_ref_sink (element);
			IntPtr msg = Native.gst_message_new_eos (element);
			try {
				for (int offset = messageTypeOffset + 8; offset <= messageTypeOffset + 24; offset += 8) {
					if (Marshal.ReadIntPtr (msg, offset) == element)
						return offset;
				}
				throw new GstException ("Unsupported GStreamer ABI (GstMessage src)");
			} finally {
				Native.gst_mini_object_unref (msg);
				Native.gst_object_unref (element);
			}
		}

		public static IntPtr MessageSource (IntPtr msg)
		{
			return Marshal.ReadIntPtr (msg, messageSrcOffset);
		}

		public static GstMessageType MessageType (IntPtr msg)
		{
			return (GstMessageType)(uint)Marshal.ReadInt32 (msg, messageTypeOffset);
		}

		/// <summary>Lee una cadena UTF-8 propiedad del llamante y la libera con g_free.</summary>
		public static string TakeString (IntPtr ptr)
		{
			if (ptr == IntPtr.Zero)
				return null;
			try {
				return Marshal.PtrToStringUTF8 (ptr);
			} finally {
				Native.g_free (ptr);
			}
		}

		/// <summary>Extrae el texto de un GError y lo libera.</summary>
		public static string TakeError (IntPtr gerror)
		{
			if (gerror == IntPtr.Zero)
				return null;
			try {
				// struct GError { GQuark domain; gint code; gchar *message; }
				IntPtr msg = Marshal.ReadIntPtr (gerror, 8);
				return Marshal.PtrToStringUTF8 (msg);
			} finally {
				Native.g_error_free (gerror);
			}
		}

		public static void ThrowIfError (IntPtr gerror, string context)
		{
			if (gerror != IntPtr.Zero)
				throw new GstException (context + ": " + TakeError (gerror));
		}

		/// <summary>Convierte una ruta local en URI file:// (o deja pasar URIs válidas).</summary>
		public static string ToUri (string pathOrUri)
		{
			Init ();
			if (string.IsNullOrEmpty (pathOrUri))
				throw new ArgumentException ("Empty path");
			if (pathOrUri.Contains ("://") && Native.gst_uri_is_valid (pathOrUri))
				return pathOrUri;
			IntPtr error;
			IntPtr uri = Native.gst_filename_to_uri (Path.GetFullPath (pathOrUri), out error);
			ThrowIfError (error, "Invalid path");
			return TakeString (uri);
		}

		public static bool HasElement (string factory)
		{
			Init ();
			IntPtr f = Native.gst_element_factory_find (factory);
			if (f == IntPtr.Zero)
				return false;
			Native.gst_object_unref (f);
			return true;
		}

		/// <summary>Asigna un objeto GStreamer a una propiedad de tipo objeto (p. ej. video-sink).</summary>
		public static void SetObjectProperty (IntPtr obj, string name, IntPtr value)
		{
			IntPtr gvalue = Marshal.AllocHGlobal (GVALUE_SIZE);
			try {
				for (int i = 0; i < GVALUE_SIZE; i++)
					Marshal.WriteByte (gvalue, i, 0);
				string typeName = Marshal.PtrToStringUTF8 (Native.g_type_name_from_instance (value));
				Native.g_value_init (gvalue, Native.g_type_from_name (typeName));
				Native.g_value_set_object (gvalue, value);
				Native.g_object_set_property (obj, name, gvalue);
				Native.g_value_unset (gvalue);
			} finally {
				Marshal.FreeHGlobal (gvalue);
			}
		}

		const int G_TYPE_DOUBLE = 15 << 2;

		public static void SetDoubleProperty (IntPtr obj, string name, double value)
		{
			IntPtr gvalue = Marshal.AllocHGlobal (GVALUE_SIZE);
			try {
				for (int i = 0; i < GVALUE_SIZE; i++)
					Marshal.WriteByte (gvalue, i, 0);
				Native.g_value_init (gvalue, (IntPtr)G_TYPE_DOUBLE);
				Native.g_value_set_double (gvalue, value);
				Native.g_object_set_property (obj, name, gvalue);
				Native.g_value_unset (gvalue);
			} finally {
				Marshal.FreeHGlobal (gvalue);
			}
		}

		public static double GetDoubleProperty (IntPtr obj, string name)
		{
			IntPtr gvalue = Marshal.AllocHGlobal (GVALUE_SIZE);
			try {
				for (int i = 0; i < GVALUE_SIZE; i++)
					Marshal.WriteByte (gvalue, i, 0);
				Native.g_value_init (gvalue, (IntPtr)G_TYPE_DOUBLE);
				Native.g_object_get_property (obj, name, gvalue);
				double v = Native.g_value_get_double (gvalue);
				Native.g_value_unset (gvalue);
				return v;
			} finally {
				Marshal.FreeHGlobal (gvalue);
			}
		}

		/// <summary>Lee el error (o aviso) de un mensaje del bus.</summary>
		public static GstException ParseError (IntPtr msg, bool warning = false)
		{
			IntPtr gerror, debug;
			if (warning)
				Native.gst_message_parse_warning (msg, out gerror, out debug);
			else
				Native.gst_message_parse_error (msg, out gerror, out debug);
			return new GstException (TakeError (gerror) ?? "Unknown error", TakeString (debug));
		}

		/// <summary>
		/// Espera hasta que el elemento termine un cambio de estado asíncrono o falle.
		/// </summary>
		public static GstStateChangeReturn WaitState (IntPtr element, TimeSpan timeout)
		{
			GstState state, pending;
			return Native.gst_element_get_state (element, out state, out pending,
				(ulong)(timeout.TotalMilliseconds * Native.NSECOND_PER_MSECOND));
		}
	}
}
