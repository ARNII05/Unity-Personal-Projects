using UnityEngine;

[RequireComponent(typeof(Animator))]
public class AncestralNecklaceUI : MonoBehaviour
{
    public static AncestralNecklaceUI Instance { get; private set; }

    private static readonly int ProtectionNoWolfHash = Animator.StringToHash("ProtectionNoWolf");
    private static readonly int ProtectionHash = Animator.StringToHash("Protection");
    private Animator animator;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        
        Instance = this;

        animator = GetComponent<Animator>();
    }

    public void PlayAnimation(bool isWolf = false)
    {
        animator.Play(isWolf ? ProtectionHash : ProtectionNoWolfHash, 0, 0f);
    }

    public void PlaySound()
    {
        AudioManager.Instance.PlaySFXSound(
            GameSounds.GetSFXSound(SFXType.AncestralNecklaceProtection),
            volume: 0.2f
        );
    }
}
