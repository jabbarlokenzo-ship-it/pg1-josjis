using System.Collections.Generic;
using UnityEngine;

namespace RFCatacombs.Gameplay
{
    /// <summary>
    /// Spawns/positions 4 to 5 chests randomly across the dungeon's 19 rooms on every run,
    /// placing the Golden Arrow inside exactly one chest and leaving the rest empty.
    /// </summary>
    public class ChestRandomizer : MonoBehaviour
    {
        [Header("Spawn Count")]
        [SerializeField] private int minChests = 4;
        [SerializeField] private int maxChests = 5;

        [Header("Reward Item")]
        [SerializeField] private Sprite goldenArrowSprite = null;

        [Header("Chest Pool & Room Positions")]
        [SerializeField] private SkullChestInteractable[] chestPool = new SkullChestInteractable[0];
        [SerializeField] private Vector3[] candidatePositions = new Vector3[0];

        private void Awake()
        {
            RandomizeChests();
        }

        public void SetSpawnData(
            SkullChestInteractable[] pool,
            Vector3[] positions,
            Sprite arrowSprite,
            int minCount = 4,
            int maxCount = 5)
        {
            chestPool = pool;
            candidatePositions = positions;
            goldenArrowSprite = arrowSprite;
            minChests = Mathf.Max(1, minCount);
            maxChests = Mathf.Max(minChests, maxCount);
        }

        /// <summary>
        /// Shuffles all candidate room coordinates, activates 4 or 5 fresh closed chests
        /// in distinct random rooms, and hides the Golden Arrow inside exactly one of them.
        /// </summary>
        public void RandomizeChests()
        {
            if (chestPool == null || chestPool.Length == 0 || candidatePositions == null || candidatePositions.Length == 0)
                return;

            var shuffled = new List<Vector3>(candidatePositions);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                Vector3 tmp = shuffled[i];
                shuffled[i] = shuffled[j];
                shuffled[j] = tmp;
            }

            int clampedMin = Mathf.Clamp(minChests, 1, Mathf.Min(chestPool.Length, shuffled.Count));
            int clampedMax = Mathf.Clamp(maxChests, clampedMin, Mathf.Min(chestPool.Length, shuffled.Count));
            int activeCount = Random.Range(clampedMin, clampedMax + 1);
            int rewardChestIndex = Random.Range(0, activeCount);

            for (int i = 0; i < chestPool.Length; i++)
            {
                var chest = chestPool[i];
                if (chest == null)
                    continue;

                if (i < activeCount)
                {
                    chest.transform.position = shuffled[i];
                    chest.ResetChest();
                    chest.SetReward(i == rewardChestIndex, goldenArrowSprite);
                    chest.gameObject.SetActive(true);
                }
                else
                {
                    chest.SetReward(false, goldenArrowSprite);
                    chest.gameObject.SetActive(false);
                }
            }
        }
    }
}
