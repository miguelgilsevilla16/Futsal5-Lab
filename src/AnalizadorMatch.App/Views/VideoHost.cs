//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using Avalonia.Controls;
using Avalonia.Platform;

namespace AnalizadorMatch.App.Views
{
	/// <summary>Ventana nativa hija donde GStreamer dibuja el vídeo (HWND en Windows).</summary>
	public class VideoHost : NativeControlHost
	{
		public event Action<IntPtr> HandleCreated;

		protected override IPlatformHandle CreateNativeControlCore (IPlatformHandle parent)
		{
			IPlatformHandle h = base.CreateNativeControlCore (parent);
			HandleCreated?.Invoke (h.Handle);
			return h;
		}
	}
}
