//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnalizadorMatch.Core.Interfaces.Multimedia;
using AnalizadorMatch.Core.Store;

namespace AnalizadorMatch.App.ViewModels
{
	/// <summary>Controles de reproducción sobre un IPlayer (GStreamer en la aplicación).</summary>
	public partial class PlayerViewModel : ObservableObject
	{
		public static readonly double[] Rates = { 0.25, 0.5, 0.75, 1, 1.5, 2 };

		readonly Func<IPlayer> factory;
		readonly DispatcherTimer timer;
		IPlayer player;
		IntPtr windowHandle;
		int fps = 25;
		bool updating;
		double? segmentStop;

		public PlayerViewModel (Func<IPlayer> factory)
		{
			this.factory = factory;
			timer = new DispatcherTimer (TimeSpan.FromMilliseconds (100), DispatcherPriority.Background, (s, e) => Refresh ());
		}

		[ObservableProperty]
		[NotifyCanExecuteChangedFor (nameof (PlayPauseCommand), nameof (NextFrameCommand), nameof (PreviousFrameCommand), nameof (SkipBackCommand), nameof (SkipForwardCommand))]
		bool loaded;

		[ObservableProperty] bool playing;
		[ObservableProperty] bool muted;

		partial void OnMutedChanged (bool value)
		{
			if (player != null)
				player.Volume = value ? 0 : 1;
		}

		[RelayCommand]
		void ToggleMute () => Muted = !Muted;

		[ObservableProperty] double position;
		[ObservableProperty] double duration = 1;
		[ObservableProperty] string timecode = "--:--:--:--";
		[ObservableProperty] string durationText = "--:--:--:--";
		[ObservableProperty] double rate = 1;
		[ObservableProperty] string error;

		public double[] RateOptions => Rates;

		public IntPtr WindowHandle {
			set {
				windowHandle = value;
				if (player != null)
					player.WindowHandle = value;
			}
		}

		public void Open (MediaFile file)
		{
			Close ();
			Error = null;
			try {
				player = factory ();
				player.Error += (s, m) => Dispatcher.UIThread.Post (() => Error = m);
				player.StateChange += (s, p) => Dispatcher.UIThread.Post (() => Playing = p);
				player.Eos += s => Dispatcher.UIThread.Post (() => Playing = false);
				if (windowHandle != IntPtr.Zero)
					player.WindowHandle = windowHandle;
				player.Volume = Muted ? 0 : 1;
				fps = file.Fps > 0 ? file.Fps : 25;
				if (!player.Open (file))
					throw new Exception ("no se pudo abrir " + file.FilePath);
				Duration = Math.Max (1, file.Duration?.MSeconds ?? 1);
				DurationText = Format (Duration);
				Loaded = true;
				timer.Start ();
			} catch (Exception ex) {
				Error = "Vídeo: " + ex.Message;
				Loaded = false;
			}
		}

		public void Close ()
		{
			timer.Stop ();
			player?.Dispose ();
			player = null;
			Loaded = Playing = false;
		}

		/// <summary>Código de tiempo HH:MM:SS:FF.</summary>
		public string Format (double ms)
		{
			var t = TimeSpan.FromMilliseconds (ms);
			return string.Format ("{0:00}:{1:00}:{2:00}:{3:00}", (int)t.TotalHours, t.Minutes, t.Seconds, t.Milliseconds * fps / 1000);
		}

		void Refresh ()
		{
			if (player == null)
				return;
			updating = true;
			Position = player.CurrentTime.MSeconds;
			updating = false;
			if (segmentStop.HasValue && Position >= segmentStop.Value) {
				segmentStop = null;
				player.Pause ();
			}
			Timecode = Format (Position);
		}

		// El usuario arrastra la barra: búsqueda precisa.
		partial void OnPositionChanged (double value)
		{
			if (!updating && player != null) {
				segmentStop = null;
				player.Seek (new Time ((int)value), true);
				Timecode = Format (value);
			}
		}

		partial void OnRateChanged (double value)
		{
			if (player != null)
				player.Rate = value;
		}

		/// <summary>Estado real del reproductor (Playing se actualiza con un pequeño retraso desde su hilo).</summary>
		public bool IsPlaying => player?.Playing == true;

		[RelayCommand (CanExecute = nameof (Loaded))]
		void PlayPause ()
		{
			segmentStop = null;
			if (player.Playing)
				player.Pause ();
			else
				player.Play ();
		}

		/// <summary>Reproduce un tramo y se detiene al final (reproducir un evento).</summary>
		public void PlaySegment (double start, double stop)
		{
			if (player == null)
				return;
			Position = start;
			segmentStop = stop;
			player.Play ();
		}

		/// <summary>Para pruebas: fuerza una lectura de la posición.</summary>
		internal void Tick () => Refresh ();

		public const int SKIP_MS = 5000;

		[RelayCommand (CanExecute = nameof (Loaded))]
		void SkipBack () => Position = Math.Max (0, Position - SKIP_MS);

		[RelayCommand (CanExecute = nameof (Loaded))]
		void SkipForward () => Position = Math.Min (Duration, Position + SKIP_MS);

		[RelayCommand (CanExecute = nameof (Loaded))]
		void NextFrame ()
		{
			player.SeekToNextFrame ();
			Refresh ();
		}

		[RelayCommand (CanExecute = nameof (Loaded))]
		void PreviousFrame ()
		{
			player.SeekToPreviousFrame ();
			Refresh ();
		}
	}
}
