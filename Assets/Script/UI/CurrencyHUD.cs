using System;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Economy
{
    [DisallowMultipleComponent]
    public sealed class CurrencyHUD : MonoBehaviour
    {
        [Serializable]
        public sealed class Row
        {
            public CurrencyType type;
            public Text label;
            public Text amount;
            public Image accent;
        }
        [SerializeField] private CurrencyManager wallet;
        [SerializeField] private ResourceCollector collector;
        [SerializeField] private Row[] rows;
        [SerializeField] private Text minedTotal;
        [SerializeField] private Text collectorStatus;
        [SerializeField] private Image progressFill;
        private void OnEnable()
        {
            if (!wallet)
                return;
            wallet.Changed += Refresh;
            Refresh(default);
        }
        private void OnDisable()
        {
            if (wallet)
                wallet.Changed -= Refresh;
        }
        private void Refresh(CurrencyType unused)
        {
            long total = 0;
            foreach (var row in rows)
            {
                for (int i = 0; i < wallet.AccountCount; i++)
                {
                    var account = wallet.GetAccount(i);
                    if (account.type != row.type)
                        continue;
                    row.label.text = account.displayName;
                    row.amount.text = account.Balance.ToString("N0");
                    row.accent.color = account.color;
                    if (account.type == CurrencyType.Iron)
                        total += account.TotalEarned;
                }
            }
            minedTotal.text = "누적 채굴 " + total.ToString("N0");
        }
        private void Update()
        {
            if (!collector)
                return;
            progressFill.fillAmount = collector.Progress;
            collectorStatus.text = collector.IsProducing
                ? "채굴 중   " + collector.Interval.ToString("0.0") + "초 / 주기"
                : "채굴 정지";
        }
    }
}
