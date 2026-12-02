using UnityEngine;

[RequireComponent(typeof(Animator))]
public class OwlUI : MonoBehaviour
{
    private static readonly int CurseEndHash = Animator.StringToHash("CurseEnd");
    private static readonly int CurseStartHash = Animator.StringToHash("CurseStart");
    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void PlayCurseStartAnimation()
    {
        animator.Play(CurseStartHash, 0, 0f);
    }

    public void PlayCurseEndAnimation()
    {
        animator.Play(CurseEndHash, 0, 0f);
    }

    public void PlayOwlCurseSound()
    {
        AudioManager.Instance.PlaySFXSound(
            GameSounds.GetSFXSound(SFXType.OwlCurse),
            volume: 0.4f
        );
    }

    public void PlayOwlPurificationSound()
    {
        AudioManager.Instance.PlaySFXSound(
            GameSounds.GetSFXSound(SFXType.OwlPurification),
            volume: 0.4f
        );
    }
}