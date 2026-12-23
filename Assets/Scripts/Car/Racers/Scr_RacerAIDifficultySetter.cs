using UnityEngine;

public class Scr_RacerAIDifficultySetter : MonoBehaviour
{
    // AI difficulty modifier
    // Easy, Normal, Hard, Expert
    [SerializeField] private string aiDifficulty = "Expert"; // AI difficulty modifier, can be set externally

    // return the AI difficulty modifier as a string
    public string GetAIDifficulty()
    {
        return aiDifficulty;
    }

}
