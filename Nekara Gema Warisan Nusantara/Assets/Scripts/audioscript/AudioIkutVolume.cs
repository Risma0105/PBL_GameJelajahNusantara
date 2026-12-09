using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

/// Pasang di objek (mis. BGVideo) yang punya AudioSource / VideoPlayer di luar AudioManager,
/// supaya volumenya ikut slider. Berlaku untuk objek ini DAN semua anaknya (termasuk yang nonaktif),
/// ditambah AudioSource tujuan milik VideoPlayer walau letaknya di objek lain.
/// Volume asli di Inspector dianggap "porsi" suara itu: hasil akhir = volume asli x volume slider.
[DisallowMultipleComponent]
public class AudioIkutVolume : MonoBehaviour
{
    public enum Tipe { BGM, SFX }

    [Tooltip("BGM = ikut slider musik. SFX = ikut slider efek suara.")]
    public Tipe tipe = Tipe.BGM;

    readonly List<AudioSource> sumber = new List<AudioSource>();
    readonly List<float> volumeAsli = new List<float>();
    VideoPlayer[] video;

    void Awake()
    {
        foreach (AudioSource a in GetComponentsInChildren<AudioSource>(true))
            Tambah(a);

        video = GetComponentsInChildren<VideoPlayer>(true);

        // Mode "Audio Source": AudioSource tujuan video bisa berada di objek lain
        foreach (VideoPlayer vp in video)
        {
            if (vp.audioOutputMode != VideoAudioOutputMode.AudioSource) continue;
            for (ushort t = 0; t < vp.controlledAudioTrackCount; t++)
                Tambah(vp.GetTargetAudioSource(t));
        }

#if UNITY_EDITOR
        string ringkas = "";
        foreach (VideoPlayer vp in video)
            ringkas += "\n   - VideoPlayer '" + vp.name + "' mode audio: " + vp.audioOutputMode;
        Debug.Log("[AudioIkutVolume] '" + name + "' (" + tipe + ") menemukan " + sumber.Count + " AudioSource dan " +
                  video.Length + " VideoPlayer." + ringkas +
                  (sumber.Count == 0 && video.Length == 0 ? "\n   !! Tidak ada yang ditemukan: komponen ini ada di objek yang salah." : ""));
#endif
    }

    void Tambah(AudioSource a)
    {
        if (a == null || sumber.Contains(a)) return;
        sumber.Add(a);
        volumeAsli.Add(a.volume);
    }

    void OnEnable()
    {
        AudioManager.SaatVolumeBerubah += Terapkan;

        foreach (VideoPlayer vp in video)
        {
            if (vp == null) continue;
            vp.prepareCompleted += SaatVideoSiap;
            vp.started += SaatVideoSiap;
        }

        Terapkan();
    }

    void OnDisable()
    {
        AudioManager.SaatVolumeBerubah -= Terapkan;

        foreach (VideoPlayer vp in video)
        {
            if (vp == null) continue;
            vp.prepareCompleted -= SaatVideoSiap;
            vp.started -= SaatVideoSiap;
        }
    }

    void SaatVideoSiap(VideoPlayer vp)
    {
        Terapkan();
    }

    void Terapkan()
    {
        float v = (tipe == Tipe.BGM) ? AudioManager.VolumeBGMEfektif : AudioManager.VolumeSFXEfektif;

        for (int i = 0; i < sumber.Count; i++)
        {
            if (sumber[i] != null)
                sumber[i].volume = volumeAsli[i] * v;
        }

        // Audio video mode "Direct" tidak lewat AudioSource, jadi diatur terpisah.
        // Hanya bisa diatur setelah video siap.
        int jalurDiatur = 0;
        foreach (VideoPlayer vp in video)
        {
            if (vp == null) continue;
            if (vp.audioOutputMode != VideoAudioOutputMode.Direct || !vp.isPrepared) continue;

            for (ushort t = 0; t < vp.audioTrackCount; t++)
            {
                vp.SetDirectAudioVolume(t, v);
                jalurDiatur++;
            }
        }

#if UNITY_EDITOR
        Debug.Log("[AudioIkutVolume] '" + name + "' diterapkan: volume slider " + v.ToString("0.00") + " | AudioSource diatur: " +
                  sumber.Count + " | jalur audio video (Direct) diatur: " + jalurDiatur);
#endif
    }
}