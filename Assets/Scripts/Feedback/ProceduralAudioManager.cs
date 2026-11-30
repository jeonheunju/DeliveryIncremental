using UnityEngine;

namespace OneSecondDelivery.Feedback
{
    /// <summary>
    /// 외부 오디오 파일 없이 12종 효과음과 2레이어 다이내믹 펜타토닉 BGM(일반 + 피버 레이어)을 실시간 합성·재생한다.
    /// </summary>
    public sealed class ProceduralAudioManager : MonoBehaviour
    {
        public static ProceduralAudioManager Instance { get; private set; }

        [Header("Optional Custom Audio Clips")]
        [SerializeField] private AudioClip customDeliveryClip = null;
        [SerializeField] private AudioClip customSweepClip = null;
        [SerializeField] private AudioClip customBellClip = null;
        [SerializeField] private AudioClip customUpgradeClip = null;

        private AudioSource _sfxSource;
        private AudioSource _bgmAmbientSource;
        private AudioSource _bgmFeverSource;

        private AudioClip _procDeliveryClip;
        private AudioClip _procSweepClip;
        private AudioClip _procBellClip;
        private AudioClip _procUpgradeClip;
        private AudioClip _procMotorClip;
        private AudioClip _procTruckHornClip;
        private AudioClip _procTrainWhistleClip;
        private AudioClip _procShipHornClip;
        private AudioClip _procJetWhooshClip;
        private AudioClip _procRocketClip;
        private AudioClip _procZoomSwooshClip;
        private AudioClip _procGoldenFanfareClip;
        private AudioClip _procRouteSnapClip;
        private AudioClip _procFeverActivateClip;

        private AudioClip _bgmAmbientClip;
        private AudioClip _bgmFeverClip;

        private float _lastDingTime;
        private float _lastSweepTime;
        private float _feverBlend;

        public float BgmVolume { get; private set; } = 0.42f;
        public float SfxVolume { get; private set; } = 0.78f;

        private static readonly float[] PentatonicSemitones = { 0f, 2f, 4f, 7f, 9f, 12f, 14f, 16f, 19f, 21f, 24f };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize()
        {
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
                _sfxSource.spatialBlend = 0f;
            }

            if (_bgmAmbientSource == null)
            {
                _bgmAmbientSource = gameObject.AddComponent<AudioSource>();
                _bgmAmbientSource.loop = true;
                _bgmAmbientSource.playOnAwake = false;
                _bgmAmbientSource.spatialBlend = 0f;
            }

            if (_bgmFeverSource == null)
            {
                _bgmFeverSource = gameObject.AddComponent<AudioSource>();
                _bgmFeverSource.loop = true;
                _bgmFeverSource.playOnAwake = false;
                _bgmFeverSource.spatialBlend = 0f;
            }

            if (_procDeliveryClip == null)
            {
                _procDeliveryClip = BuildMarimbaDingClip();
                _procSweepClip = BuildBubblePopClip();
                _procBellClip = BuildBicycleBellClip();
                _procUpgradeClip = BuildUpgradeChimeClip();
                _procMotorClip = BuildMotorRevClip();
                _procTruckHornClip = BuildHornClip("Proc_TruckHorn", 260f, 325f, 0.36f);
                _procTrainWhistleClip = BuildHornClip("Proc_TrainWhistle", 495f, 620f, 0.55f);
                _procShipHornClip = BuildHornClip("Proc_ShipHorn", 92f, 118f, 0.80f);
                _procJetWhooshClip = BuildWhooshClip("Proc_JetWhoosh", 0.55f, 220f, 1200f);
                _procRocketClip = BuildRocketLaunchClip();
                _procZoomSwooshClip = BuildWhooshClip("Proc_ZoomSwoosh", 0.75f, 480f, 95f);
                _procGoldenFanfareClip = BuildGoldenFanfareClip();
                _procRouteSnapClip = BuildRouteSnapClip();
                _procFeverActivateClip = BuildFeverActivateClip();

                _bgmAmbientClip = BuildAmbientBgmLoop();
                _bgmFeverClip = BuildFeverBgmLoop();

                _bgmAmbientSource.clip = _bgmAmbientClip;
                _bgmFeverSource.clip = _bgmFeverClip;
                _bgmAmbientSource.Play();
                _bgmFeverSource.Play();
            }

            ApplyBgmVolumes();
        }

        public void SetVolumes(float bgm, float sfx)
        {
            BgmVolume = Mathf.Clamp01(bgm);
            SfxVolume = Mathf.Clamp01(sfx);
            ApplyBgmVolumes();
        }

        public void SetFeverIntensity(float blend)
        {
            _feverBlend = Mathf.Clamp01(blend);
            ApplyBgmVolumes();
        }

        private void ApplyBgmVolumes()
        {
            if (_bgmAmbientSource != null)
            {
                _bgmAmbientSource.volume = BgmVolume * Mathf.Lerp(0.45f, 0.25f, _feverBlend);
            }
            if (_bgmFeverSource != null)
            {
                _bgmFeverSource.volume = BgmVolume * (_feverBlend * 0.52f);
            }
        }

        public void PlayDeliveryDing(int combo, bool boosted)
        {
            if (_sfxSource == null || Time.unscaledTime - _lastDingTime < 0.035f) return;
            _lastDingTime = Time.unscaledTime;
            int stepIdx = Mathf.Clamp(combo - 1, 0, PentatonicSemitones.Length - 1);
            float semitone = PentatonicSemitones[stepIdx] + (boosted ? 2f : 0f);
            _sfxSource.pitch = Mathf.Pow(2f, semitone / 12f);
            _sfxSource.PlayOneShot(customDeliveryClip != null ? customDeliveryClip : _procDeliveryClip, (boosted ? 0.34f : 0.24f) * SfxVolume);
        }

        public void PlaySweepPop()
        {
            if (_sfxSource == null || Time.unscaledTime - _lastSweepTime < 0.045f) return;
            _lastSweepTime = Time.unscaledTime;
            _sfxSource.pitch = Random.Range(0.96f, 1.16f);
            _sfxSource.PlayOneShot(customSweepClip != null ? customSweepClip : _procSweepClip, 0.24f * SfxVolume);
        }

        public void PlayBicycleBell() => PlayOneShotSafe(customBellClip != null ? customBellClip : _procBellClip, 0.42f);
        public void PlayUpgradeChime() => PlayOneShotSafe(customUpgradeClip != null ? customUpgradeClip : _procUpgradeClip, 0.38f);
        public void PlayMotorRev() => PlayOneShotSafe(_procMotorClip, 0.38f);
        public void PlayTruckHorn() => PlayOneShotSafe(_procTruckHornClip, 0.36f);
        public void PlayTrainWhistle() => PlayOneShotSafe(_procTrainWhistleClip, 0.42f);
        public void PlayShipHorn() => PlayOneShotSafe(_procShipHornClip, 0.44f);
        public void PlayJetWhoosh() => PlayOneShotSafe(_procJetWhooshClip, 0.38f);
        public void PlayRocketLaunch() => PlayOneShotSafe(_procRocketClip, 0.55f);
        public void PlayZoomOutSwoosh() => PlayOneShotSafe(_procZoomSwooshClip, 0.48f);
        public void PlayGoldenFanfare() => PlayOneShotSafe(_procGoldenFanfareClip, 0.46f);
        public void PlayRouteSnap() => PlayOneShotSafe(_procRouteSnapClip, 0.35f, Random.Range(0.95f, 1.08f));
        public void PlayFeverActivate() => PlayOneShotSafe(_procFeverActivateClip, 0.50f);

        private void PlayOneShotSafe(AudioClip clip, float scale, float pitch = 1f)
        {
            if (_sfxSource == null || clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, scale * SfxVolume);
        }

        // ─── 프로시저럴 파형 합성기 ───

        private static AudioClip BuildMarimbaDingClip()
        {
            const int sr = 44100;
            const float dur = 0.22f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 16f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.72f + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.28f) * env;
            }
            return MakeClip("Proc_DeliveryDing", data, sr);
        }

        private static AudioClip BuildBubblePopClip()
        {
            const int sr = 44100;
            const float dur = 0.09f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float norm = (float)i / n;
                float freq = Mathf.Lerp(360f, 920f, norm);
                phase += 2f * Mathf.PI * freq / sr;
                data[i] = Mathf.Sin(phase) * Mathf.Sin(norm * Mathf.PI) * 0.65f;
            }
            return MakeClip("Proc_SweepPop", data, sr);
        }

        private static AudioClip BuildBicycleBellClip()
        {
            const int sr = 44100;
            const float dur = 0.42f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Min(1f, Mathf.Exp(-t * 14f) + (t >= 0.16f ? Mathf.Exp(-(t - 0.16f) * 12f) : 0f));
                data[i] = (Mathf.Sin(2f * Mathf.PI * 2150f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 3225f * t) * 0.4f) * env * 0.55f;
            }
            return MakeClip("Proc_BicycleBell", data, sr);
        }

        private static AudioClip BuildUpgradeChimeClip()
        {
            const int sr = 44100;
            const float dur = 0.34f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float n1 = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * Mathf.Exp(-t * 10f);
                float n2 = t >= 0.09f ? Mathf.Sin(2f * Mathf.PI * 783.99f * (t - 0.09f)) * Mathf.Exp(-(t - 0.09f) * 9f) : 0f;
                data[i] = (n1 + n2) * 0.5f;
            }
            return MakeClip("Proc_UpgradeChime", data, sr);
        }

        private static AudioClip BuildMotorRevClip()
        {
            const int sr = 44100;
            const float dur = 0.38f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float norm = (float)i / n;
                float freq = Mathf.Lerp(90f, 240f, Mathf.Sin(norm * Mathf.PI * 0.85f));
                phase += 2f * Mathf.PI * freq / sr;
                float saw = (Mathf.Repeat(phase / (2f * Mathf.PI), 1f) * 2f - 1f) * 0.4f + Mathf.Sin(phase) * 0.6f;
                data[i] = saw * Mathf.Sin(norm * Mathf.PI) * 0.5f;
            }
            return MakeClip("Proc_MotorRev", data, sr);
        }

        private static AudioClip BuildHornClip(string name, float f1, float f2, float dur)
        {
            const int sr = 44100;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float norm = (float)i / n;
                float env = Mathf.Min(1f, t / 0.03f) * (1f - Mathf.Pow(norm, 2.5f));
                float wave = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.45f
                           + Mathf.Sin(2f * Mathf.PI * f1 * 2f * t) * 0.15f;
                data[i] = wave * env * 0.55f;
            }
            return MakeClip(name, data, sr);
        }

        private static AudioClip BuildWhooshClip(string name, float dur, float startFreq, float endFreq)
        {
            const int sr = 44100;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float norm = (float)i / n;
                float env = Mathf.Sin(norm * Mathf.PI);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float alpha = Mathf.Lerp(0.04f, 0.25f, norm);
                lp = lp + alpha * (white - lp);

                float freq = Mathf.Lerp(startFreq, endFreq, norm);
                phase += 2f * Mathf.PI * freq / sr;
                data[i] = (lp * 0.6f + Mathf.Sin(phase) * 0.4f) * env * 0.6f;
            }
            return MakeClip(name, data, sr);
        }

        private static AudioClip BuildRocketLaunchClip()
        {
            const int sr = 44100;
            const float dur = 1.15f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            var rng = new System.Random(9001);
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float norm = (float)i / n;
                float env = Mathf.Min(1f, norm * 8f) * (1f - norm * 0.7f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp + 0.08f * (white - lp);
                phase += 2f * Mathf.PI * Mathf.Lerp(65f, 180f, norm) / sr;
                data[i] = (lp * 0.75f + Mathf.Sin(phase) * 0.35f) * env * 0.75f;
            }
            return MakeClip("Proc_Rocket", data, sr);
        }

        private static AudioClip BuildGoldenFanfareClip()
        {
            const int sr = 44100;
            const float dur = 0.55f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float sum = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    float start = k * 0.07f;
                    if (t >= start)
                    {
                        float dt = t - start;
                        sum += Mathf.Sin(2f * Mathf.PI * notes[k] * dt) * Mathf.Exp(-dt * 8f) * 0.35f;
                    }
                }
                data[i] = sum;
            }
            return MakeClip("Proc_GoldenFanfare", data, sr);
        }

        private static AudioClip BuildRouteSnapClip()
        {
            const int sr = 44100;
            const float dur = 0.12f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                data[i] = Mathf.Sin(2f * Mathf.PI * 980f * t) * Mathf.Exp(-t * 28f) * 0.6f;
            }
            return MakeClip("Proc_RouteSnap", data, sr);
        }

        private static AudioClip BuildFeverActivateClip()
        {
            const int sr = 44100;
            const float dur = 0.45f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float norm = (float)i / n;
                float freq = Mathf.Lerp(260f, 1046f, norm * norm);
                phase += 2f * Mathf.PI * freq / sr;
                data[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 1.5f) * 0.3f) * Mathf.Sin(norm * Mathf.PI) * 0.65f;
            }
            return MakeClip("Proc_FeverActivate", data, sr);
        }

        private static AudioClip BuildAmbientBgmLoop()
        {
            const int sr = 22050;
            const float dur = 8.0f; // 120 BPM 4마디 루프
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            float[] chordRoots = { 130.81f, 164.81f, 146.83f, 196.00f }; // C3, E3, D3, G3
            float[] arp = { 261.63f, 329.63f, 392.00f, 523.25f, 392.00f, 329.63f, 293.66f, 440.00f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                int bar = Mathf.Min(3, (int)(t / 2.0f));
                float barT = Mathf.Repeat(t, 2.0f);
                float padEnv = Mathf.Sin(Mathf.Clamp01(barT / 2.0f) * Mathf.PI);
                float pad = (Mathf.Sin(2f * Mathf.PI * chordRoots[bar] * t) +
                             Mathf.Sin(2f * Mathf.PI * chordRoots[bar] * 1.5f * t) * 0.45f) * padEnv * 0.22f;

                int step = (int)(t / 0.5f) % arp.Length;
                float stepT = Mathf.Repeat(t, 0.5f);
                float pluckEnv = Mathf.Min(1f, stepT / 0.01f) * Mathf.Exp(-stepT * 5.2f);
                float pluck = Mathf.Sin(2f * Mathf.PI * arp[step] * t) * pluckEnv * 0.16f;

                data[i] = pad + pluck;
            }
            return MakeClip("Proc_BGM_Ambient", data, sr);
        }

        private static AudioClip BuildFeverBgmLoop()
        {
            const int sr = 22050;
            const float dur = 4.0f; // 업비트 16비트 아르페지오 + 킥 펄스
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            float[] notes = { 261.63f, 392.00f, 523.25f, 659.25f, 587.33f, 440.00f, 523.25f, 783.99f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float beatT = Mathf.Repeat(t, 0.5f);
                float kick = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 45f, Mathf.Clamp01(beatT * 8f)) * beatT) * Mathf.Exp(-beatT * 14f) * 0.35f;

                int step = (int)(t / 0.125f) % notes.Length;
                float st = Mathf.Repeat(t, 0.125f);
                float lead = (Mathf.Sin(2f * Mathf.PI * notes[step] * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * notes[step] * 2f * t) * 0.2f)
                           * Mathf.Exp(-st * 12f) * 0.24f;

                data[i] = kick + lead;
            }
            return MakeClip("Proc_BGM_Fever", data, sr);
        }

        private static AudioClip MakeClip(string name, float[] data, int sampleRate)
        {
            var clip = AudioClip.Create(name, data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
