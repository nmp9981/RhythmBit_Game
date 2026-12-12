using JumpBit.Core;
using UnityEngine;

namespace JumpBit
{
    /// <summary>판정마다 효과음을 낸다. 음악과 따로 음량을 조절할 수 있게 별도 AudioSource 를 쓴다.</summary>
    public sealed class JudgeSounds
    {
        readonly AudioSource _source;
        readonly AudioClip _perfect, _good, _miss;

        public int Played { get; private set; }

        public JudgeSounds(GameObject owner, float volume)
        {
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.volume = volume;
            int rate = AudioSettings.outputSampleRate;
            _perfect = Clip("Perfect", SoundSynth.Perfect(rate), rate);
            _good = Clip("Good", SoundSynth.Good(rate), rate);
            _miss = Clip("Miss", SoundSynth.Miss(rate), rate);
        }

        public void Play(Grade grade)
        {
            _source.PlayOneShot(grade switch
            {
                Grade.Perfect => _perfect,
                Grade.Good => _good,
                _ => _miss,
            });
            Played++;
        }

        static AudioClip Clip(string name, float[] samples, int rate)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
