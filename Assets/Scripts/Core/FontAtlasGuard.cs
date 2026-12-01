using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.Core
{
    /// <summary>
    /// 레거시 동적 폰트(NanumGothic) 아틀라스 깨짐 방지기 (치명 A5).
    ///
    /// WebGL 빌드에서 동적 폰트 아틀라스가 실행 중 재구축되면, 이미 그려져 있던
    /// 텍스트 메시의 UV가 새 아틀라스와 어긋나 엉뚱한 글자로 보인다
    /// (같은 문자열이 어떤 때는 맞고 어떤 때는 틀리는 증상).
    ///
    /// 대책은 두 가지를 함께 쓰는 것이다.
    /// 1) 부팅 직후, 게임에 등장하는 모든 문자를 실제 사용 폰트 크기·스타일로 예열해
    ///    런타임 아틀라스 재구축 자체를 줄인다.
    /// 2) 그래도 재구축이 일어나면(Font.textureRebuilt) 모든 Text 메시를 즉시 다시 만든다.
    /// </summary>
    public sealed class FontAtlasGuard : MonoBehaviour
    {
        /// <summary>게임 내 정적 텍스트에서 추출한 문자 집합(+ASCII/기호).</summary>
        private const string WarmCharacters = " !#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[]^_`abcdefghijklmnopqrstuvwxyz{|}~·×—•…₩←↑→↓↔≈①②③④▲▶▼★☆區가각간감강개객거건것게격결경계고곡골곳공과관광괴교구국권궤규그극근글금"
            + "급기길까깎깔께꽃끌끝나낙남났내너넓네노논놓누눌는늘능니닐닝다단닫달당대더덕던덤데도돌동되됩두뒤드득든들등디딕딩때또뚫라란랍래랙랜램랩략량러럭런럴럼레려력례로록론료루류륙률륨르른를름릉리릭린립링마만말맑맛망매먼메며면명모목무묶문물미밀및바박반받발방배밴밸뱀버번벌범베벨벽변별병보복본볼부분붉붕붙브블비빠"
            + "빨사삭산상새샌생서석선설성세션소속손송쇄수순숨스습승시식신싣실심싱쏘씩씬아악안압았앞액야약양어얻엄업없었에엔여역연열엽영예오온올와완왕왜외요용우운울웃원웜웨위윕유율으은을음의이익인일임입잇있자작잔잠장재저적전절점접정제젝져조족존종좌주준줌줍중즉증지직진질집징짧차착책처척천철첫체초촘총최추축출충층치칙"
            + "친카칸커컨케켓콤콩쿄쿨크클킨킬킵킹타탄탈택터테템토톤톱통퇴투튜트특튼티팅파판패팬퍼페편포폭폰표풍프플피필하한할함합핫항해핵했행허험현협형호홀홍화확환활황회획횡효후훑휠휴흡";

        /// <summary>실제로 한글 본문이 쓰이는 크기들.</summary>
        private static readonly int[] WarmSizes = { 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 22, 23, 24 };

        /// <summary>큰 글씨는 숫자·기호 위주(금액/플로팅 텍스트)라 문자 집합을 좁힌다(아틀라스 절약).</summary>
        private const string LargeCharacters = "0123456789.,+-x/%():[] KMGBTs한글배달수익피버콤보스킬원";

        private static readonly int[] LargeSizes = { 34, 35, 36, 46 };

        private static readonly FontStyle[] WarmStyles = { FontStyle.Normal, FontStyle.Bold };

        private bool _initialized;
        private bool _queuedRebuild;
        private float _lastRebuildAt = -10f;

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            Font.textureRebuilt += HandleTextureRebuilt;
            StartCoroutine(WarmUpRoutine());
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= HandleTextureRebuilt;
        }

        private IEnumerator WarmUpRoutine()
        {
            Font font = ProceduralVisuals.GetUIFont(16);
            if (font != null)
            {
                try
                {
                    for (int s = 0; s < WarmSizes.Length; s++)
                    {
                        for (int f = 0; f < WarmStyles.Length; f++)
                        {
                            font.RequestCharactersInTexture(WarmCharacters, WarmSizes[s], WarmStyles[f]);
                        }
                    }

                    for (int s = 0; s < LargeSizes.Length; s++)
                    {
                        for (int f = 0; f < WarmStyles.Length; f++)
                        {
                            font.RequestCharactersInTexture(LargeCharacters, LargeSizes[s], WarmStyles[f]);
                        }
                    }
                }
                catch (UnityException ex)
                {
                    Debug.LogWarning($"[FontAtlasGuard] 폰트 예열 실패(동적 폰트가 아닐 수 있음): {ex.Message}");
                }
            }

            // 예열 중 재구축이 일어났다면, UI 생성이 끝난 다음 프레임에 한 번만 다시 그린다.
            yield return null;
            yield return null;
            RebuildAllText();
        }

        private void HandleTextureRebuilt(Font font)
        {
            if (_queuedRebuild) return;
            if (Time.unscaledTime - _lastRebuildAt < 0.1f) return;

            _queuedRebuild = true;
            _lastRebuildAt = Time.unscaledTime;
            StartCoroutine(RebuildNextFrame());
        }

        private IEnumerator RebuildNextFrame()
        {
            yield return null;
            RebuildAllText();
            _queuedRebuild = false;
        }

        /// <summary>모든 Text 컴포넌트가 현재 아틀라스로 메시를 다시 만들도록 강제한다.</summary>
        public static void RebuildAllText()
        {
            Text[] texts = Resources.FindObjectsOfTypeAll<Text>();
            for (int i = 0; i < texts.Length; i++)
            {
                Text t = texts[i];
                if (t == null || !t.isActiveAndEnabled) continue;
                t.enabled = false;
                t.enabled = true;
            }

            Canvas.ForceUpdateCanvases();
        }
    }
}
