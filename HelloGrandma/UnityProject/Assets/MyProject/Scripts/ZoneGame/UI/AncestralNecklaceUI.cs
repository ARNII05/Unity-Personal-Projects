using UnityEngine;

[RequireComponent(typeof(Animator))]
public class AncestralNecklaceUI : MonoBehaviour
{
    private static readonly int ProtectionNoWolfHash = Animator.StringToHash("ProtectionNoWolf");
    private static readonly int ProtectionHash = Animator.StringToHash("Protection");
    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void PlayAnimation(bool isNecklace)
    {
        animator.Play(isNecklace ? ProtectionHash : ProtectionNoWolfHash, 0, 0f);
    }

    public void PlaySound()
    {
        AudioManager.Instance.PlaySFXSound(
            GameSounds.GetSFXSound(SFXType.OwlPurification),
            volume: 0.4f
        );
    }
}
