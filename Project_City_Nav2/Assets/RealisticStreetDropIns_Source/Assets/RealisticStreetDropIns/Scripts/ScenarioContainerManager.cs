using System.Collections.Generic;
using UnityEngine;

public class ScenarioContainerManager : MonoBehaviour
{
    public List<GameObject> scenarios = new List<GameObject>();
    public int CurrentScenarioIndex { get; private set; } = 0;

    public string ActiveScenarioName => (scenarios.Count > 0 && CurrentScenarioIndex < scenarios.Count && scenarios[CurrentScenarioIndex] != null) 
        ? scenarios[CurrentScenarioIndex].name 
        : "None";

    void Start()
    {
        ActivateScenario(0);
    }

    public void ActivateScenario(int index)
    {
        if (scenarios.Count == 0) return;

        CurrentScenarioIndex = Mathf.Clamp(index, 0, scenarios.Count - 1);

        for (int i = 0; i < scenarios.Count; i++)
        {
            if (scenarios[i] != null)
            {
                scenarios[i].SetActive(i == CurrentScenarioIndex);
            }
        }
    }

    public void NextScenario()
    {
        if (scenarios.Count == 0) return;
        int nextIndex = (CurrentScenarioIndex + 1) % scenarios.Count;
        ActivateScenario(nextIndex);
    }

    public void PreviousScenario()
    {
        if (scenarios.Count == 0) return;
        int prevIndex = (CurrentScenarioIndex - 1 + scenarios.Count) % scenarios.Count;
        ActivateScenario(prevIndex);
    }
}