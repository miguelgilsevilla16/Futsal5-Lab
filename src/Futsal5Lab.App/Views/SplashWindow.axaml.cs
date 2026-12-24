//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Futsal5Lab.App.Views
{
	public partial class SplashWindow : Window
	{
		public SplashWindow ()
		{
			AvaloniaXamlLoader.Load (this);
		}
	}
}
