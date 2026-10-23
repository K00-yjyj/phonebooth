using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class InteractionMineralResource : InteractiveObject {
	public string animatorTriggerInterrupt;
	[HideInInspector] public float health = 1f;
	public float oneHitAmount = 0.1f;
    public List<GameObject> visualLeftovers;
    public AudioSource audioPosition;
	public List<AudioClip> audioClips;
	public Item requirements;

	public override bool InteractionConditionsCheck (Character character) {
		return requirements.CheckAvailability (character.inventory);
	}

	public override void PlayInteractionAudio (Character character) {
		base.PlayInteractionAudio (character);
		AudioClip randomClip = audioClips [Random.Range (0, audioClips.Count)];
		audioPosition.PlayOneShot (randomClip);
		health -= oneHitAmount;

        float step = 1f / (visualLeftovers.Count - 1);
        int visualIndex = Mathf.CeilToInt(health / step);
        if (visualIndex < 1) visualIndex = 1;
        for (int i = 0; i < visualLeftovers.Count; i++)
        {
            visualLeftovers[i].SetActive(i == visualIndex);
        }
        
		if (health <= 0f) {
            for (int i = 0; i < visualLeftovers.Count; i++)
            {
                visualLeftovers[i].SetActive(i == 0);
            }
            character.InterruptInteraction ();
			interactionStartCollider.gameObject.SetActive (false);
			gameObject.SetActive (false);
		}
	}

	public override void ReachInteraction (Character character) {
		base.ReachInteraction (character);
	}

	public override void StartInteraction (Character character) {
		base.StartInteraction (character);
		character.ItemsInHand[requirements.visualIndex].SetActive (true);
	}

	public override void InterruptInteraction (Character character) {
		base.InterruptInteraction (character);
		character.animator.SetTrigger (Animator.StringToHash (animatorTriggerInterrupt));
		character.cameraController.ChangeOrbitCenter (character.cameraCenter);
		character.interaction.SetState (CharacterInteraction.State.InterruptInteraction);
        character.interaction.RetrieveControlToCharacter();

    }

	public override void RetrieveControlToCharacter (Character character) {
		base.RetrieveControlToCharacter (character);
		character.ItemsInHand[requirements.visualIndex].SetActive (false);
	}
}
