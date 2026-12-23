using Newtonsoft.Json;
using System;
using System.Diagnostics;
using System.IO;

namespace NamelessRogue.Engine.Components
{
	public class GameSettings
	{
		//--- Display (pixel resolution is the source of truth) ---
		/// <summary>Window width in pixels (includes the HUD area).</summary>
		public int PreferredWidth { get; set; } = 1780; // 20 chars * 64 px + 500 px HUD
		/// <summary>Window height in pixels.</summary>
		public int PreferredHeight { get; set; } = 960; // 15 chars * 64 px
		public bool IsFullScreen { get; set; }
		public bool VSync { get; set; } = true;
		public bool Multisampling { get; set; } = true;

		//--- Audio ---
		/// <summary>Overall volume multiplier applied to everything (0-1).</summary>
		public float MasterVolume { get; set; } = 1.0f;
		/// <summary>Music volume multiplier (0-1), applied on top of master.</summary>
		public float MusicVolume { get; set; } = 1.0f;
		/// <summary>Sound effects volume multiplier (0-1), applied on top of master.</summary>
		public float SfxVolume { get; set; } = 1.0f;
		public bool IsMuted { get; set; }

		//--- UI ---
		public int FontSize { get; set; } = 64;
		public int Zoom { get; set; } = 1;
		/// <summary>Width reserved for the HUD sidebar, in pixels.</summary>
		public float HudWidth { get; set; } = 500f;

		//--- Character grid derived from the pixel resolution (legacy API) ---
		public int GetWidth()
		{
			return Math.Max(1, (PreferredWidth - (int)HudWidth) / FontSize);
		}

		public int GetHeight()
		{
			return Math.Max(1, PreferredHeight / FontSize);
		}

		public int GetWidthZoomed()
		{
			return GetWidth() * Zoom;
		}

		public int GetHeightZoomed()
		{
			return GetHeight() * Zoom;
		}

		public int GetFontSize()
		{
			return FontSize;
		}

		public int GetFontSizeZoomed()
		{
			return FontSize / Zoom;
		}

		public void setFontSize(int fontSize)
		{
			FontSize = fontSize;
		}

		//--- Persistence ---
		/// <summary>Loads settings from a JSON file; returns defaults if the file is missing or unreadable.</summary>
		public static GameSettings Load(string path)
		{
			try
			{
				if (File.Exists(path))
				{
					var loaded = JsonConvert.DeserializeObject<GameSettings>(File.ReadAllText(path));
					if (loaded != null)
					{
						loaded.ClampValues();
						return loaded;
					}
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine($"Failed to load settings from '{path}': {ex.Message}");
			}
			return new GameSettings();
		}

		/// <summary>Saves settings as indented JSON; failures are swallowed so exiting is never blocked.</summary>
		public void Save(string path)
		{
			try
			{
				ClampValues();
				File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
			}
			catch (Exception ex)
			{
				Debug.WriteLine($"Failed to save settings to '{path}': {ex.Message}");
			}
		}

		private void ClampValues()
		{
			PreferredWidth = Math.Max(640, PreferredWidth);
			PreferredHeight = Math.Max(480, PreferredHeight);
			MasterVolume = Math.Clamp(MasterVolume, 0f, 1f);
			MusicVolume = Math.Clamp(MusicVolume, 0f, 1f);
			SfxVolume = Math.Clamp(SfxVolume, 0f, 1f);
			FontSize = Math.Max(8, FontSize);
			Zoom = Math.Max(1, Zoom);
			HudWidth = Math.Max(0f, HudWidth);
		}
	}
}