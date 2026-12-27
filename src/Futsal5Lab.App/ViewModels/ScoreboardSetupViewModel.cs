//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using Futsal5Lab.App.Scoreboard;
using Futsal5Lab.Core.Store;

namespace Futsal5Lab.App.ViewModels
{
	public enum SetupState { Closed, Searching, Found, Manual }

	/// <summary>
	/// Al abrir un vídeo: busca el marcador (reloj), lo enseña para confirmarlo o pide marcarlo a mano,
	/// y ofrece «partido sin crono». Después recorre el vídeo para localizar las paradas del reloj.
	/// </summary>
	public partial class ScoreboardSetupViewModel : ObservableObject
	{
		public const string AUTO = "auto";

		readonly Project project;
		readonly Func<string, IFrameSource> factory;
		readonly Action changed;
		CancellationTokenSource cts;
		SKBitmap frame;
		ScoreboardInfo found;

		public ScoreboardSetupViewModel (Project project, Func<string, IFrameSource> factory, Action changed)
		{
			this.project = project;
			this.factory = factory;
			this.changed = changed;
		}

		/// <summary>Se llama cuando cambian las paradas del reloj (para refrescar el marcador).</summary>
		public event Action StopsChanged;

		[ObservableProperty, NotifyPropertyChangedFor (nameof (IsOpen), nameof (BlocksVideo), nameof (IsSearching), nameof (CanConfirm), nameof (CanDraw))]
		SetupState state = SetupState.Closed;
		[ObservableProperty] double progress;
		[ObservableProperty] string message = "";
		[ObservableProperty] Bitmap image;
		[ObservableProperty] Bitmap crop;
		[ObservableProperty] Rect region;
		[ObservableProperty] string scanText = "";
		[ObservableProperty, NotifyPropertyChangedFor (nameof (BlocksVideo))] bool scanPopup;
		[ObservableProperty] double scanProgress;

		/// <summary>El vídeo (ventana nativa) tapa cualquier ventana emergente: se oculta mientras haya una.</summary>
		public bool BlocksVideo => IsOpen || ScanPopup;

		[RelayCommand]
		void HideScan () => ScanPopup = false;

		[RelayCommand]
		void CancelScan ()
		{
			cts?.Cancel ();
			ScanPopup = false;
		}

		public bool IsOpen => State != SetupState.Closed;
		public bool IsSearching => State == SetupState.Searching;
		public bool CanConfirm => State == SetupState.Found || (State == SetupState.Manual && Region.Width > 0.004 && Region.Height > 0.004);
		public bool CanDraw => State == SetupState.Manual;
		public bool IsScanning => ScanText.Length > 0;
		public bool NeedsSetup => project.Scoreboard == null;

		partial void OnRegionChanged (Rect value)
		{
			OnPropertyChanged (nameof (CanConfirm));
			UpdateCrop ();
		}

		partial void OnScanTextChanged (string value) => OnPropertyChanged (nameof (IsScanning));

		static int Workers => Math.Clamp (Environment.ProcessorCount / 2, 2, 6);

		int DurationMs => Math.Max (1, project.Description.FileSet.FirstOrDefault ()?.Duration?.MSeconds ?? 1);

		string FilePath => project.Description.FileSet.FirstOrDefault ()?.FilePath;

		[RelayCommand]
		async Task Redo () => await Start ();

		/// <summary>Empieza la búsqueda automática del marcador.</summary>
		public async Task Start ()
		{
			if (factory == null || FilePath == null)
				return;
			cts?.Cancel ();
			cts = new CancellationTokenSource ();
			var ct = cts.Token;
			State = SetupState.Searching;
			Progress = 0;
			Message = "Buscando el marcador del partido…";
			Image = null; Crop = null; Region = default; found = null;
			var prog = new Progress<double> (v => Progress = v * 100);
			try {
				var (info, bmp) = await Task.Run (() => {
					var mf = project.Description.FileSet.FirstOrDefault ();
					var r = ScoreboardDetector.Detect (() => factory (FilePath), true, DurationMs, Workers, prog, ct,
						(int)(mf?.VideoWidth ?? 0), (int)(mf?.VideoHeight ?? 0));
					using var src = factory (FilePath);
					var wins = ScoreboardDetector.Windows (DurationMs);
					int at = wins.Count > 1 ? wins [1].Start + 2000 : DurationMs / 3;
					return (r, src.GetFrame (at));
				}, ct);
				SetFrame (bmp);
				found = info;
				if (info != null) {
					Region = new Rect (info.X, info.Y, info.W, info.H);
					Message = "He encontrado un marcador. ¿Es el reloj del partido?";
					State = SetupState.Found;
				} else {
					Message = "No he encontrado el marcador. Dibuja un rectángulo ajustado solo a los dígitos del tiempo (MM:SS), o indica que el partido no tiene crono.";
					State = SetupState.Manual;
				}
			} catch (OperationCanceledException) {
			} catch (Exception e) {
				Message = "No se pudo analizar el vídeo (" + e.Message + "). Puedes marcar el reloj a mano o elegir «sin crono».";
				State = SetupState.Manual;
			}
		}

		void SetFrame (SKBitmap bmp)
		{
			frame?.Dispose ();
			frame = bmp;
			if (bmp == null) {
				Image = null;
				return;
			}
			using var img = SKImage.FromBitmap (bmp);
			using var data = img.Encode (SKEncodedImageFormat.Png, 100);
			Image = new Bitmap (new MemoryStream (data.ToArray ()));
			UpdateCrop ();
		}

		void UpdateCrop ()
		{
			var png = CropPng (frame, Region.X, Region.Y, Region.Width, Region.Height);
			Crop = png == null ? null : new Bitmap (new MemoryStream (png));
		}

		/// <summary>Recorte PNG de una zona (fracciones del fotograma), ampliado para verlo bien. Null si no hay fotograma o zona.</summary>
		public static byte[] CropPng (SKBitmap frame, double fx, double fy, double fw, double fh)
		{
			if (frame == null || fw <= 0 || fh <= 0)
				return null;
			int x = Math.Clamp ((int)(fx * frame.Width), 0, frame.Width - 1);
			int y = Math.Clamp ((int)(fy * frame.Height), 0, frame.Height - 1);
			int w = Math.Clamp ((int)(fw * frame.Width), 1, frame.Width - x);
			int h = Math.Clamp ((int)(fh * frame.Height), 1, frame.Height - y);
			using var sub = new SKBitmap ();
			if (!frame.ExtractSubset (sub, new SKRectI (x, y, x + w, y + h)))
				return null;
			int scale = Math.Max (1, Math.Min (400 / w, 120 / h));
			using var big = sub.Resize (new SKImageInfo (w * scale, h * scale), new SKSamplingOptions (SKFilterMode.Nearest));
			using var img = SKImage.FromBitmap (big ?? sub);
			using var data = img.Encode (SKEncodedImageFormat.Png, 100);
			return data.ToArray ();
		}

		[RelayCommand]
		void Draw ()
		{
			Region = default;
			Message = "Dibuja un rectángulo ajustado solo a los dígitos del tiempo (MM:SS), sin goles, faltas ni la fecha de la cámara.";
			State = SetupState.Manual;
		}

		[RelayCommand]
		void Cancel ()
		{
			cts?.Cancel ();
			State = SetupState.Closed;
		}

		[RelayCommand]
		void NoClock ()
		{
			cts?.Cancel ();
			project.Scoreboard = new ScoreboardInfo { NoClock = true };
			Finish ();
		}

		[RelayCommand]
		void Confirm ()
		{
			if (!CanConfirm)
				return;
			ScoreboardInfo info;
			if (State == SetupState.Found && found != null)
				info = found;
			else {
				// Zona dibujada: se vigila entera (las cifras de los minutos casi no cambian, las de segundos sí)
				info = new ScoreboardInfo { Manual = true, X = Region.X, Y = Region.Y, W = Region.Width, H = Region.Height,
					PulseX = Region.X, PulseY = Region.Y, PulseW = Region.Width, PulseH = Region.Height };
			}
			info.CropPng = CropPng (frame, info.X, info.Y, info.W, info.H);
			project.Scoreboard = info;
			Finish ();
			StopsChanged?.Invoke ();
			_ = ScanStops ();
		}

		void Finish ()
		{
			State = SetupState.Closed;
			changed?.Invoke ();
		}

		/// <summary>Registro del análisis del reloj (carpeta de datos de la app, reloj.log) para poder diagnosticar fallos.</summary>
		static void WriteLog (string line)
		{
			try {
				string dir = Path.Combine (Environment.GetFolderPath (Environment.SpecialFolder.LocalApplicationData), "Futsal5Lab");
				Directory.CreateDirectory (dir);
				File.AppendAllText (Path.Combine (dir, "reloj.log"), DateTime.Now.ToString ("yyyy-MM-dd HH:mm:ss ") + line + Environment.NewLine);
			} catch {
			}
		}

		/// <summary>Recorre el vídeo y marca las paradas del reloj (nodos «auto» del Timer «Reloj parado»).</summary>
		public async Task ScanStops ()
		{
			var info = project.Scoreboard;
			if (factory == null || FilePath == null || info == null || info.NoClock)
				return;
			cts?.Cancel ();
			cts = new CancellationTokenSource ();
			var ct = cts.Token;
			ScanText = "Analizando reloj 0 %";
			ScanProgress = 0;
			ScanPopup = true;
			var prog = new Progress<double> (v => { ScanProgress = v * 100; ScanText = string.Format ("Analizando reloj {0:0} %", v * 100); });
			try {
				var file = project.Description.FileSet.First ();
				int vw = (int)file.VideoWidth, vh = (int)file.VideoHeight;
				ScoreboardDetector.Log ??= WriteLog;
				WriteLog ("analizando " + FilePath + " (" + vw + "x" + vh + ", " + DurationMs + " ms)");
				var time = System.Diagnostics.Stopwatch.StartNew ();
				var res = await Task.Run (() => {
					using var probe = factory (FilePath);
					if (probe is not ICropSource || vw <= 0 || vh <= 0)
						WriteLog ("sin lectura precisa: " + (probe is ICropSource ? "tamaño del vídeo desconocido" : "lector sin recorte"));
					// Lector con recorte nativo: lectura a 10 Hz y resolución original (más preciso); si no, el método antiguo
					if (probe is ICropSource && vw > 0 && vh > 0) {
						try {
							var minutes = new List<LastMinuteTrack> ();
							var n = ScoreboardDetector.ScanClockNative (() => factory (FilePath), true, info, vw, vh, DurationMs, Workers, prog, ct, minutes, MatchTime.PeriodMs (project) / 1000);
							if (n.StartMs != null)
								return (n.Stops, n.StartMs, n.Ticks.Select (k => (int)Math.Round (k.Ms)).ToList (), n.Starts, minutes);
						} catch (OperationCanceledException) {
							throw;
						} catch (Exception e) {
							WriteLog ("lectura precisa del reloj falló: " + e);
						}
						// Sin lectura nativa válida: método anterior
					}
					WriteLog ("usando el método aproximado (1 vez por segundo)");
					var o = ScoreboardDetector.ScanClock (() => factory (FilePath), true, info, DurationMs, Workers, prog, ct);
					return (o.Stops, o.StartMs, (List<int>)null, (List<int>)null, (List<LastMinuteTrack>)null);
				}, ct);
				WriteLog ("análisis en " + (int)time.Elapsed.TotalSeconds + " s con " + Workers + " lectores (" + Environment.ProcessorCount + " hilos)");
				ct.ThrowIfCancellationRequested ();
				if (project.Scoreboard != info)
					return;
				info.LastMinutes = res.Item5;
				info.StartMs = res.StartMs;
				info.Ticks = res.Item3;
				info.PeriodStarts = res.Item4;
				ApplyStops (res.Stops);
			} catch (OperationCanceledException) {
			} catch (Exception e) {
				WriteLog ("error: " + e);
				Message = "No se pudo leer el reloj durante el vídeo (" + e.Message + "). Puedes marcar el inicio a mano.";
			} finally {
				ScanText = "";
				ScanPopup = false;
			}
		}

		public void ApplyStops (List<(int Start, int Stop)> stops)
		{
			var timer = project.Timers.FirstOrDefault (t => t.Name == MatchClockViewModel.STOPS);
			if (timer == null && stops.Count > 0)
				project.Timers.Add (timer = new Futsal5Lab.Core.Store.Timer { Name = MatchClockViewModel.STOPS });
			if (timer != null) {
				timer.Nodes.RemoveAll (n => n.Name == AUTO);
				foreach (var s in stops)
					timer.Nodes.Add (new TimeNode { Name = AUTO, Start = new Time (s.Start), Stop = new Time (s.Stop) });
				timer.Nodes.Sort ((a, b) => a.Start.MSeconds.CompareTo (b.Start.MSeconds));
			}
			changed?.Invoke ();
			StopsChanged?.Invoke ();
		}
	}
}
