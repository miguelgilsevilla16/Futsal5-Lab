//
//  Copyright (C) 2011 Andoni Morales Alastruey
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 2 of the License, or
//  (at your option) any later version.
//
//  This program is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY; without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with this program; if not, write to the Free Software
//  Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA 02110-1301, USA.
//
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using SkiaSharp;

namespace AnalizadorMatch.Core.Common
{
	using SImage = SkiaSharp.SKBitmap;

	/// <summary>
	/// Imagen en memoria (antes Gdk.Pixbuf, ahora SkiaSharp).
	/// Se serializa como PNG, igual que en LongoMatch 1.1.1, para mantener
	/// la compatibilidad con los ficheros existentes.
	/// </summary>
	[Serializable]
	public class Image: ISerializable, IDisposable
	{
		/// <summary>Límite de seguridad para imágenes decodificadas desde ficheros (lado máximo).</summary>
		public const int MAX_DECODED_SIDE = 16384;

		SImage image;

		public Image (SImage image)
		{
			this.image = image;
		}

		public Image (string filename) : this (LoadBitmap (filename))
		{
		}

		public SImage Value {
			get {
				return image;
			}
		}

		public void Dispose ()
		{
			if (image != null) {
				image.Dispose ();
				image = null;
			}
		}

		public int Width {
			get {
				return image.Width;
			}
		}

		public int Height {
			get {
				return image.Height;
			}
		}

		public void ScaleInplace ()
		{
			ScaleInplace (Constants.MAX_THUMBNAIL_SIZE, Constants.MAX_THUMBNAIL_SIZE);
		}

		public void ScaleFactor (int destWidth, int destHeight,
		                         out double scaleX, out double scaleY, out Point offset)
		{
			ScaleFactor (Width, Height, destWidth, destHeight, out scaleX, out scaleY, out offset);
		}

		public static void ScaleFactor (int imgWidth, int imgHeight, int destWidth, int destHeight,
		                                out double scaleX, out double scaleY, out Point offset)
		{
			int oWidth = 0;
			int oHeight = 0;

			ComputeScale (imgWidth, imgHeight, destWidth, destHeight, out oWidth, out oHeight);
			scaleX = (double)oWidth / imgWidth;
			scaleY = (double)oHeight / imgHeight;
			offset = new Point ((destWidth - oWidth) / 2, (destHeight - oHeight) / 2);
		}

		public static void ComputeScale (int inWidth, int inHeight, int maxOutWidth, int maxOutHeight,
		                                 out int outWidth, out int outHeight)
		{
			outWidth = maxOutWidth;
			outHeight = maxOutHeight;

			double par = (double)inWidth / (double)inHeight;
			double outPar = (double)maxOutWidth / (double)maxOutHeight;

			if (outPar > par) {
				outWidth = Math.Min (maxOutWidth, (int)(outHeight * par));
			} else {
				outHeight = Math.Min (maxOutHeight, (int)(outWidth / par));
			}
		}

		// this constructor is automatically called during deserialization
		protected Image (SerializationInfo info, StreamingContext context)
		{
			try {
				image = Deserialize ((byte[])info.GetValue ("pngbuf", typeof(byte[]))).Value;
			} catch {
				image = null;
			}
		}

		// this method is automatically called during serialization
		public void GetObjectData (SerializationInfo info, StreamingContext context)
		{
			try {
				info.AddValue ("pngbuf", Serialize ());
			} catch {
				info.AddValue ("pngbuf", null);
			}
		}

		public virtual byte[] Serialize ()
		{
			if (image == null)
				return null;
			using (SKImage img = SKImage.FromBitmap (image))
			using (SKData data = img.Encode (SKEncodedImageFormat.Png, 100)) {
				return data.ToArray ();
			}
		}

		public static Image Deserialize (byte[] ser)
		{
			if (ser == null)
				throw new ArgumentNullException (nameof (ser));
			return new Image (Decode (ser));
		}

		public Image Scale (int maxWidth, int maxHeight)
		{
			return new Image (Scale (image, maxWidth, maxHeight));
		}

		public void ScaleInplace (int maxWidth, int maxHeight)
		{
			SImage scaled = Scale (image, maxWidth, maxHeight);
			image.Dispose ();
			image = scaled;
		}

		public void Save (string filename)
		{
			using (FileStream fs = new FileStream (filename, FileMode.Create, FileAccess.Write)) {
				byte[] buf = Serialize ();
				fs.Write (buf, 0, buf.Length);
			}
		}

		public static Image LoadFromResource (string resource)
		{
			Assembly assembly = Assembly.GetCallingAssembly ();
			using (Stream s = assembly.GetManifestResourceStream (resource)) {
				if (s == null)
					throw new FileNotFoundException ("Resource not found", resource);
				using (MemoryStream ms = new MemoryStream ()) {
					s.CopyTo (ms);
					return new Image (Decode (ms.ToArray ()));
				}
			}
		}

		public static Image LoadFromFile (string filename)
		{
			return new Image (LoadBitmap (filename));
		}

		public static Image LoadFromFile (string filename, int width, int height)
		{
			using (SImage original = LoadBitmap (filename)) {
				SImage resized = original.Resize (new SKImageInfo (width, height, SKColorType.Rgba8888,
					                 SKAlphaType.Premul), new SKSamplingOptions (SKFilterMode.Linear));
				return new Image (resized);
			}
		}

		/// <summary>
		/// Superpone <paramref name="image2"/> sobre <paramref name="image1"/>
		/// (por ejemplo, un dibujo sobre un fotograma).
		/// </summary>
		public static Image Composite (Image image1, Image image2)
		{
			SImage dest = new SImage (new SKImageInfo (image1.Width, image1.Height,
				              SKColorType.Rgba8888, SKAlphaType.Premul));
			using (SKCanvas canvas = new SKCanvas (dest)) {
				canvas.Clear (SKColors.Transparent);
				canvas.DrawBitmap (image1.Value, 0, 0);
				canvas.DrawBitmap (image2.Value, 0, 0);
			}
			return new Image (dest);
		}

		static SImage Scale (SImage pix, int maxWidth, int maxHeight)
		{
			int width, height;

			ComputeScale (pix.Width, pix.Height, maxWidth, maxHeight, out width, out height);
			width = Math.Max (1, width);
			height = Math.Max (1, height);
			return pix.Resize (new SKImageInfo (width, height, pix.ColorType, pix.AlphaType),
				new SKSamplingOptions (SKFilterMode.Linear));
		}

		static SImage LoadBitmap (string filename)
		{
			return Decode (File.ReadAllBytes (filename));
		}

		static bool LooksLikeSvg (byte[] data)
		{
			int i = 0;
			// BOM UTF-8
			if (data.Length >= 3 && data [0] == 0xEF && data [1] == 0xBB && data [2] == 0xBF)
				i = 3;
			while (i < data.Length && char.IsWhiteSpace ((char)data [i]))
				i++;
			if (i >= data.Length || data [i] != (byte)'<')
				return false;
			int len = Math.Min (data.Length - i, 4096);
			string head = System.Text.Encoding.UTF8.GetString (data, i, len);
			return head.IndexOf ("<svg", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		/// <summary>
		/// Rasteriza un SVG a su tamaño natural (Gdk.Pixbuf lo hacía mediante librsvg).
		/// </summary>
		static SImage DecodeSvg (byte[] data)
		{
			using (var svg = new Svg.Skia.SKSvg ())
			using (var ms = new MemoryStream (data)) {
				SKPicture picture = svg.Load (ms);
				if (picture == null)
					throw new FormatException ("Invalid SVG data");
				SKRect bounds = picture.CullRect;
				int w = (int)Math.Ceiling (bounds.Width);
				int h = (int)Math.Ceiling (bounds.Height);
				if (w <= 0 || h <= 0 || w > MAX_DECODED_SIDE || h > MAX_DECODED_SIDE)
					throw new FormatException ("Image dimensions out of range");
				SImage bmp = new SImage (new SKImageInfo (w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
				using (SKCanvas canvas = new SKCanvas (bmp)) {
					canvas.Clear (SKColors.Transparent);
					canvas.Translate (-bounds.Left, -bounds.Top);
					canvas.DrawPicture (picture);
				}
				return bmp;
			}
		}

		static SImage Decode (byte[] data)
		{
			if (LooksLikeSvg (data))
				return DecodeSvg (data);
			using (SKCodec codec = SKCodec.Create (new MemoryStream (data))) {
				if (codec == null)
					throw new FormatException ("Unsupported or corrupt image data");
				if (codec.Info.Width <= 0 || codec.Info.Height <= 0 ||
				    codec.Info.Width > MAX_DECODED_SIDE || codec.Info.Height > MAX_DECODED_SIDE)
					throw new FormatException ("Image dimensions out of range");
				// Formato normalizado y sin espacio de color: así la ida y vuelta
				// PNG -> imagen -> PNG produce siempre los mismos bytes.
				SKImageInfo info = new SKImageInfo (codec.Info.Width, codec.Info.Height,
					                   SKColorType.Rgba8888, SKAlphaType.Premul);
				SImage bmp = SImage.Decode (codec, info);
				if (bmp == null)
					throw new FormatException ("Unsupported or corrupt image data");
				return bmp;
			}
		}
	}
}
