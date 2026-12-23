using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Sounds;
using NamelessRogue.shell;
using SharpDX;
using System;
using System.Collections.Generic;
using System.Text;

namespace NamelessRogue.Engine.Systems
{
	//TODO implement music looping
	public class SoundPlaySystem : BaseSystem
	{
		public override HashSet<Type> Signature { get; } = new HashSet<Type>();
		public List<SoundEffectInstance> SoundInstances { get; set; } = new List<SoundEffectInstance>();
		public Song CurrentSong {get;set; }
		bool songsFadeIn = true;
		float fadespeed = 0.0001f;
		float maxVolume = 1f;
		bool isFadingIn = false;
		private void _fadeIn(double delta)
		{
			float volume = MediaPlayer.Volume;
			volume += (float)(delta * fadespeed);
			if (volume > maxVolume)
			{
				volume = maxVolume;
				isFadingIn = false;
			}
			MediaPlayer.Volume = volume;
		}

		public override void Update(GameTime gameTime, NamelessGame namelessGame)
		{
			//return;

			if (isFadingIn)
			{
				_fadeIn(gameTime.ElapsedGameTime.Milliseconds);
			}

			var settings = namelessGame.GetSettings();

			while (namelessGame.Commander.DequeueCommand(out PlaySoundCommand command))
			{
				if (command.IsSong)
				{
					bool soundExists = SoundsHolder.SongDictionary.TryGetValue(command.SoundToPlay, out var sound);

					MediaPlayer.Stop();
					if (soundExists)
					{
						MediaPlayer.IsMuted = settings.IsMuted;
						MediaPlayer.Play(sound);
						MediaPlayer.IsRepeating = true;

						float targetVolume = command.Volume * settings.MusicVolume * settings.MasterVolume;
						if (songsFadeIn)
						{
							MediaPlayer.Volume = 0;
							maxVolume = targetVolume;
							isFadingIn = true;
						}
						else
						{
							MediaPlayer.Volume = targetVolume;
						}
					}
				}
				else
				{
					if (!settings.IsMuted)
					{
						SoundsHolder.SoundDictionary.TryGetValue(command.SoundToPlay, out var sound);
						sound?.Play(command.Volume * settings.SfxVolume * settings.MasterVolume, Random.Shared.NextFloat(0,0.1f), 0);
					}
				}
			}

			while (namelessGame.Commander.DequeueCommand(out MuteUnmuteSoundCommand command))
			{
				MediaPlayer.IsMuted = command.IsMuted;
			}

			while (namelessGame.Commander.DequeueCommand(out ChangeVolumeCommand command))
			{
				MediaPlayer.Volume = command.Volume;
			}
		}
	}
}