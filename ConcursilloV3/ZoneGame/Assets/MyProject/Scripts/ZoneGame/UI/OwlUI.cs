using UnityEngine;

[RequireComponent(typeof(Animator))]
public class OwlUI : MonoBehaviour
{
    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void PlayCurseStartAnimation()
    {
        animator.Play("CurseStart", 0, 0f);
    }

    public void PlayCurseEndAnimation()
    {
        animator.Play("CurseEnd", 0, 0f);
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