using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Буфер ротації колоди (рука + черга) за принципом Single Responsibility (SRP).
    // Спільний для DeckManager та AIController, безпечно підтримує колоди з 1..N карт.
    public class CardDeckBuffer
    {
        private readonly int handSize;
        private readonly List<CardData> currentHand = new List<CardData>();
        private readonly Queue<CardData> cardQueue = new Queue<CardData>();

        public IReadOnlyList<CardData> CurrentHand => currentHand;
        public CardData NextCard => (cardQueue.Count > 0) ? cardQueue.Peek() : null;
        public int HandCount => currentHand.Count;
        public int QueueCount => cardQueue.Count;

        public CardDeckBuffer(int maxHandSize = DeckManager.HAND_SIZE)
        {
            handSize = Mathf.Max(1, maxHandSize);
        }

        public void Initialize(IReadOnlyList<CardData> sourceCards, bool shuffle = true, bool warnIfUndersized = true)
        {
            currentHand.Clear();
            cardQueue.Clear();

            if (sourceCards == null || sourceCards.Count == 0) return;

            List<CardData> validCards = new List<CardData>(sourceCards.Count);
            for (int i = 0; i < sourceCards.Count; i++)
            {
                if (sourceCards[i] != null) validCards.Add(sourceCards[i]);
            }

            if (validCards.Count == 0) return;

            if (warnIfUndersized && validCards.Count < handSize)
            {
                Debug.LogWarning($"[CardDeckBuffer] У колоді лише {validCards.Count} карт (менше ніж {handSize} слотів руки).");
            }

            if (shuffle)
            {
                for (int i = 0; i < validCards.Count; i++)
                {
                    int r = Random.Range(i, validCards.Count);
                    CardData temp = validCards[i];
                    validCards[i] = validCards[r];
                    validCards[r] = temp;
                }
            }

            int initialHandCount = Mathf.Min(handSize, validCards.Count);
            for (int i = 0; i < initialHandCount; i++)
            {
                currentHand.Add(validCards[i]);
            }

            for (int i = initialHandCount; i < validCards.Count; i++)
            {
                cardQueue.Enqueue(validCards[i]);
            }
        }

        public CardData GetCardInSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= currentHand.Count) return null;
            return currentHand[slotIndex];
        }

        public CardData RotateSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= currentHand.Count) return null;

            CardData playedCard = currentHand[slotIndex];
            CardData replacementCard;

            if (cardQueue.Count > 0)
            {
                replacementCard = cardQueue.Dequeue();
                cardQueue.Enqueue(playedCard);
            }
            else
            {
                replacementCard = playedCard;
            }

            currentHand[slotIndex] = replacementCard;
            return replacementCard;
        }
    }
}
