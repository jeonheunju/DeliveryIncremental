using OneSecondDelivery.Core;
using UnityEngine;

namespace OneSecondDelivery.Bootstrap
{
    /// <summary>
    /// 기존 Week 1 씬과의 하위 호환성 래퍼. 실행 시 전체 게임 부트스트래퍼(GameBootstrapper)로 자동 위임한다.
    /// </summary>
    public sealed class Week1MvpBootstrapper : MonoBehaviour
    {
        [SerializeField] private GameConfig gameConfig;

        private void Start()
        {
            InitializeAll();
        }

        public void InitializeAll()
        {
            GameBootstrapper full = GetComponent<GameBootstrapper>();
            if (full == null)
            {
                full = FindAnyObjectByType<GameBootstrapper>();
            }
            if (full == null)
            {
                full = gameObject.AddComponent<GameBootstrapper>();
            }
            full.InitializeAll();
        }
    }
}
