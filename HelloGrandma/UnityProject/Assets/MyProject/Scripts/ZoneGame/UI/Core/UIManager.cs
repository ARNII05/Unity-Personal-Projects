using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Video;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [SerializeField] private GameObject transitionCanvas;
    [SerializeField] private VideoPlayer transitionVideo;

    private Action onTransitionCovered;

    [SerializeField] private float zoneChangeDelay = 0.5f;

    Player player;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        transitionVideo.loopPointReached += OnTransitionFinished;
    }

    public void PlayZoneTransition(Action onCovered, Player player)
    {
        this.player = player;

        AudioManager.Instance.PlaySFXSound(GameSounds.GetSFXSound(SFXType.ZoneTransition), 0.2f);

        player.SetState(PlayerState.Transitioning);

        onTransitionCovered = onCovered;

        transitionCanvas.SetActive(true);

        transitionVideo.Stop();
        transitionVideo.Play();

        StartCoroutine(WaitForTransition());
    }

    private IEnumerator WaitForTransition()
    {
        yield return new WaitForSeconds(zoneChangeDelay);

        if (onTransitionCovered != null)
        {
            Action action = onTransitionCovered;
            onTransitionCovered = null;

            action.Invoke();
        }
    }

    private void OnTransitionFinished(VideoPlayer videoPlayer)
    {
        transitionCanvas.SetActive(false);

        if (player.LocalState == PlayerState.Transitioning)
            player.SetState(PlayerState.Normal);
    }

    private void OnDestroy()
    {
        if (transitionVideo != null)
            transitionVideo.loopPointReached -= OnTransitionFinished;
    }
}