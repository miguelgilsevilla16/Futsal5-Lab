//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
//  Capa mínima de P/Invoke sobre la API C de GStreamer 1.x / GLib.
//  Sustituye a libcesarplayer (C, GStreamer 0.10) del Programa A.
//
using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace LongoMatch.Multimedia.GStreamer.Interop
{
	internal static class Lib
	{
		public const string Gst = "gstreamer";
		public const string GObject = "gobject";
		public const string GLib = "glib";
		public const string PbUtils = "gstpbutils";
		public const string Video = "gstvideo";
		public const string App = "gstapp";

		static bool registered;

		/// <summary>Resuelve los nombres lógicos a las bibliotecas reales de cada SO.</summary>
		public static void RegisterResolver ()
		{
			if (registered)
				return;
			registered = true;
			NativeLibrary.SetDllImportResolver (typeof(Lib).Assembly, Resolve);
		}

		static IntPtr Resolve (string name, Assembly assembly, DllImportSearchPath? path)
		{
			string real = MapName (name);
			if (real == null)
				return IntPtr.Zero;
			IntPtr handle;
			NativeLibrary.TryLoad (real, assembly, path, out handle);
			return handle;
		}

		internal static string MapName (string name)
		{
			bool win = OperatingSystem.IsWindows ();
			bool mac = OperatingSystem.IsMacOS ();
			switch (name) {
			case Gst:
				return win ? "gstreamer-1.0-0.dll" : mac ? "libgstreamer-1.0.0.dylib" : "libgstreamer-1.0.so.0";
			case GObject:
				return win ? "gobject-2.0-0.dll" : mac ? "libgobject-2.0.0.dylib" : "libgobject-2.0.so.0";
			case GLib:
				return win ? "glib-2.0-0.dll" : mac ? "libglib-2.0.0.dylib" : "libglib-2.0.so.0";
			case PbUtils:
				return win ? "gstpbutils-1.0-0.dll" : mac ? "libgstpbutils-1.0.0.dylib" : "libgstpbutils-1.0.so.0";
			case Video:
				return win ? "gstvideo-1.0-0.dll" : mac ? "libgstvideo-1.0.0.dylib" : "libgstvideo-1.0.so.0";
			case App:
				return win ? "gstapp-1.0-0.dll" : mac ? "libgstapp-1.0.0.dylib" : "libgstapp-1.0.so.0";
			}
			return null;
		}
	}

	internal enum GstState
	{
		VoidPending = 0,
		Null = 1,
		Ready = 2,
		Paused = 3,
		Playing = 4
	}

	internal enum GstStateChangeReturn
	{
		Failure = 0,
		Success = 1,
		Async = 2,
		NoPreroll = 3
	}

	internal enum GstFormat
	{
		Undefined = 0,
		Default = 1,
		Bytes = 2,
		Time = 3,
		Buffers = 4,
		Percent = 5
	}

	[Flags]
	internal enum GstSeekFlags
	{
		None = 0,
		Flush = 1 << 0,
		Accurate = 1 << 1,
		KeyUnit = 1 << 2,
		Segment = 1 << 3,
		Trickmode = 1 << 4,
		SnapBefore = 1 << 5,
		SnapAfter = 1 << 6,
	}

	internal enum GstSeekType
	{
		None = 0,
		Set = 1,
		End = 2
	}

	[Flags]
	internal enum GstMessageType : uint
	{
		Unknown = 0,
		Eos = 1u << 0,
		Error = 1u << 1,
		Warning = 1u << 2,
		Info = 1u << 3,
		Tag = 1u << 4,
		Buffering = 1u << 5,
		StateChanged = 1u << 6,
		StepDone = 1u << 8,
		Element = 1u << 15,
		DurationChanged = 1u << 18,
		AsyncDone = 1u << 21,
	}

	internal enum GstMapFlags
	{
		Read = 1,
		Write = 2
	}

	/// <summary>GstMapInfo (ABI estable en GStreamer 1.x).</summary>
	[StructLayout (LayoutKind.Sequential)]
	internal struct GstMapInfo
	{
		public IntPtr memory;
		public int flags;
		public IntPtr data;
		public UIntPtr size;
		public UIntPtr maxsize;
		[MarshalAs (UnmanagedType.ByValArray, SizeConst = 4)]
		public IntPtr[] user_data;
		[MarshalAs (UnmanagedType.ByValArray, SizeConst = 4)]
		public IntPtr[] _gst_reserved;
	}

	internal static class Native
	{
		public const ulong CLOCK_TIME_NONE = ulong.MaxValue;
		public const long NSECOND_PER_MSECOND = 1000000;

		// ---- GLib / GObject ----
		[DllImport (Lib.GLib)] public static extern void g_free (IntPtr mem);
		[DllImport (Lib.GLib)] public static extern void g_error_free (IntPtr error);
		[DllImport (Lib.GLib)] public static extern void g_list_free (IntPtr list);
		[DllImport (Lib.GObject)] public static extern IntPtr g_object_ref (IntPtr obj);
		[DllImport (Lib.GObject)] public static extern IntPtr g_object_ref_sink (IntPtr obj);
		[DllImport (Lib.GObject)] public static extern void g_object_unref (IntPtr obj);
		[DllImport (Lib.GObject)] public static extern void g_object_set_property (IntPtr obj, string name, IntPtr value);
		[DllImport (Lib.GObject)] public static extern void g_object_get_property (IntPtr obj, string name, IntPtr value);
		[DllImport (Lib.GObject)] public static extern IntPtr g_value_init (IntPtr value, IntPtr gtype);
		[DllImport (Lib.GObject)] public static extern void g_value_unset (IntPtr value);
		[DllImport (Lib.GObject)] public static extern void g_value_set_object (IntPtr value, IntPtr obj);
		[DllImport (Lib.GObject)] public static extern void g_value_set_double (IntPtr value, double v);
		[DllImport (Lib.GObject)] public static extern double g_value_get_double (IntPtr value);
		[DllImport (Lib.GObject)] public static extern IntPtr g_type_name_from_instance (IntPtr instance);
		[DllImport (Lib.GObject)] public static extern IntPtr g_type_from_name (string name);
		[DllImport (Lib.GObject)] public static extern IntPtr g_object_class_find_property (IntPtr klass, string name);

		// ---- GStreamer core ----
		[DllImport (Lib.Gst)] public static extern bool gst_init_check (IntPtr argc, IntPtr argv, out IntPtr error);
		[DllImport (Lib.Gst)] public static extern bool gst_is_initialized ();
		[DllImport (Lib.Gst)] public static extern IntPtr gst_version_string ();
		[DllImport (Lib.Gst)] public static extern IntPtr gst_parse_launch (string description, out IntPtr error);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_element_factory_make (string factory, string name);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_parse_bin_from_description (string description, bool ghostUnlinkedPads, out IntPtr error);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_element_factory_find (string name);
		[DllImport (Lib.Gst)] public static extern void gst_object_unref (IntPtr obj);
		[DllImport (Lib.Gst)] public static extern GstStateChangeReturn gst_element_set_state (IntPtr element, GstState state);
		[DllImport (Lib.Gst)] public static extern GstStateChangeReturn gst_element_get_state (IntPtr element, out GstState state, out GstState pending, ulong timeout);
		[DllImport (Lib.Gst)] public static extern bool gst_element_seek (IntPtr element, double rate, GstFormat format, GstSeekFlags flags,
		                                                                 GstSeekType startType, long start, GstSeekType stopType, long stop);
		[DllImport (Lib.Gst)] public static extern bool gst_element_query_position (IntPtr element, GstFormat format, out long cur);
		[DllImport (Lib.Gst)] public static extern bool gst_element_query_duration (IntPtr element, GstFormat format, out long duration);
		[DllImport (Lib.Gst)] public static extern bool gst_element_send_event (IntPtr element, IntPtr evt);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_event_new_step (GstFormat format, ulong amount, double rate, bool flush, bool intermediate);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_element_get_bus (IntPtr element);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_bin_get_by_name (IntPtr bin, string name);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_bus_timed_pop_filtered (IntPtr bus, ulong timeout, GstMessageType types);
		[DllImport (Lib.Gst)] public static extern void gst_bus_set_flushing (IntPtr bus, bool flushing);
		[DllImport (Lib.Gst)] public static extern void gst_mini_object_unref (IntPtr obj);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_message_new_eos (IntPtr src);
		[DllImport (Lib.Gst)] public static extern void gst_message_parse_error (IntPtr msg, out IntPtr gerror, out IntPtr debug);
		[DllImport (Lib.Gst)] public static extern void gst_message_parse_warning (IntPtr msg, out IntPtr gerror, out IntPtr debug);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_message_get_structure (IntPtr msg);
		[DllImport (Lib.Gst)] public static extern void gst_message_parse_state_changed (IntPtr msg, out GstState oldState, out GstState newState, out GstState pending);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_element_get_static_pad (IntPtr element, string name);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_pad_get_current_caps (IntPtr pad);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_filename_to_uri (string filename, out IntPtr error);
		[DllImport (Lib.Gst)] public static extern bool gst_uri_is_valid (string uri);
		[DllImport (Lib.Gst)] public static extern void gst_util_set_object_arg (IntPtr obj, string name, string value);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_sample_get_buffer (IntPtr sample);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_sample_get_caps (IntPtr sample);
		[DllImport (Lib.Gst)] public static extern bool gst_buffer_map (IntPtr buffer, ref GstMapInfo info, GstMapFlags flags);
		[DllImport (Lib.Gst)] public static extern void gst_buffer_unmap (IntPtr buffer, ref GstMapInfo info);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_caps_get_structure (IntPtr caps, uint index);
		[DllImport (Lib.Gst)] public static extern uint gst_caps_get_size (IntPtr caps);
		[DllImport (Lib.Gst)] public static extern bool gst_structure_get_int (IntPtr structure, string field, out int value);
		[DllImport (Lib.Gst)] public static extern bool gst_structure_get_fraction (IntPtr structure, string field, out int num, out int den);
		[DllImport (Lib.Gst)] public static extern IntPtr gst_structure_get_name (IntPtr structure);

		// ---- App ----
		[DllImport (Lib.App)] public static extern IntPtr gst_app_sink_try_pull_preroll (IntPtr appsink, ulong timeout);

		// ---- Video ----
		[DllImport (Lib.Video)] public static extern void gst_video_overlay_set_window_handle (IntPtr overlay, IntPtr handle);
		[DllImport (Lib.Video)] public static extern void gst_video_overlay_expose (IntPtr overlay);
		[DllImport (Lib.Video)] public static extern IntPtr gst_video_overlay_get_type ();

		// ---- PbUtils (discoverer) ----
		[DllImport (Lib.PbUtils)] public static extern IntPtr gst_discoverer_new (ulong timeout, out IntPtr error);
		[DllImport (Lib.PbUtils)] public static extern IntPtr gst_discoverer_discover_uri (IntPtr discoverer, string uri, out IntPtr error);
		[DllImport (Lib.PbUtils)] public static extern int gst_discoverer_info_get_result (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern ulong gst_discoverer_info_get_duration (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern IntPtr gst_discoverer_info_get_stream_info (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern IntPtr gst_discoverer_info_get_video_streams (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern IntPtr gst_discoverer_info_get_audio_streams (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern IntPtr gst_discoverer_info_get_container_streams (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern void gst_discoverer_stream_info_list_free (IntPtr list);
		[DllImport (Lib.PbUtils)] public static extern IntPtr gst_discoverer_stream_info_get_caps (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern uint gst_discoverer_video_info_get_width (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern uint gst_discoverer_video_info_get_height (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern uint gst_discoverer_video_info_get_framerate_num (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern uint gst_discoverer_video_info_get_framerate_denom (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern uint gst_discoverer_video_info_get_par_num (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern uint gst_discoverer_video_info_get_par_denom (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern bool gst_discoverer_video_info_is_image (IntPtr info);
		[DllImport (Lib.PbUtils)] public static extern IntPtr gst_pb_utils_get_codec_description (IntPtr caps);
	}
}
