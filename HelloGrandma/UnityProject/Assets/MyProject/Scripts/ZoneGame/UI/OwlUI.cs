using UnityEngine;

[RequireComponent(typeof(Animator))]
public class OwlUI : MonoBehaviour
{
    private static readonly int CurseEndHash = Animator.StringToHash("CurseEnd");
    private static readonly int CurseEndTalismanHash = Animator.StringToHash("CurseEndTalisman");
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

    public void PlayCurseEndAnimation(bool isTalisman)
    {
        if (isTalisman)
        {
            animator.Play(CurseEndTalismanHash, 0, 0f);
        }
        else
        {
            animator.Play(CurseEndHash, 0, 0f);
        }
    }

    public void PlayOwlPurificationSound()
    {
        AudioManager.Instance.PlaySFXSound(
            GameSounds.GetSFXSound(SFXType.OwlPurification),
            volume: 0.4f
        );
    }

    public void PlayOwlCurseSound()
    {
        AudioManager.Instance.PlaySFXSound(
            GameSounds.GetSFXSound(SFXType.OwlCurse),
            volume: 0.4f
        );
    }
}