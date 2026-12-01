using System;
using OneSecondDelivery.Core;
using UnityEngine;

namespace OneSecondDelivery.Map
{
    /// <summary>
    /// 가게 옆에 수북이 쌓였다가 배달원에게 포물선으로 흡입되는 풀링 가능한 3D 택배 상자.
    /// </summary>
    public sealed class ParcelBox : MonoBehaviour
    {
        private enum MotionState
        {
            Idle,
            Placing,
            Flying
        }

        private ObjectPool<ParcelBox> _pool;
        private MotionState _state;
        private float _elapsed;
        private float _duration;
        private Vector3 _startPos;
        private Vector3 _targetPos;
        private Transform _flyReceiver;
        private Vector3 _flyLocalOffset;
        private Action _onArrived;
        private Vector3 _baseScale = Vector3.one;

        public static ParcelBox Create(Transform parent, GameConfig config)
        {
            var root = new GameObject("ParcelBox");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            var box = root.AddComponent<ParcelBox>();

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "BoxBody";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.36f, 0.28f, 0.36f);
            DestroyImmediateSafe(body.GetComponent<Collider>());
            body.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(config.parcelBoxColor, 0.12f, true);

            var tape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tape.name = "BoxTape";
            tape.transform.SetParent(root.transform, false);
            tape.transform.localPosition = new Vector3(0f, 0.145f, 0f);
            tape.transform.localScale = new Vector3(0.37f, 0.02f, 0.10f);
            DestroyImmediateSafe(tape.GetComponent<Collider>());
            tape.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(config.parcelTapeColor, 0.10f, true);

            return box;
        }

        public void SetPool(ObjectPool<ParcelBox> pool)
        {
            _pool = pool;
        }

        /// <summary>풀에 즉시 반납한다 (집어 던지기로 상자를 들어낼 때 사용).</summary>
        public void ReturnToPool()
        {
            _state = MotionState.Idle;
            if (_pool != null)
            {
                _pool.Release(this);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        public void PlaceInStack(Vector3 targetPos, float yawDegrees = 0f)
        {
            _state = MotionState.Placing;
            _elapsed = 0f;
            _duration = 0.16f;
            _targetPos = targetPos;
            _startPos = targetPos + new Vector3(0f, 0.42f, 0f);
            _flyReceiver = null;
            _onArrived = null;

            transform.position = _startPos;
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            transform.localScale = _baseScale * 0.45f;
        }

        public void FlyToTarget(Transform receiver, Vector3 localOffset, float duration, Action onArrived)
        {
            _state = MotionState.Flying;
            _elapsed = 0f;
            _duration = Mathf.Max(0.06f, duration);
            _startPos = transform.position;
            _flyReceiver = receiver;
            _flyLocalOffset = localOffset;
            _onArrived = onArrived;
        }

        private void Update()
        {
            if (_state == MotionState.Idle)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            if (_state == MotionState.Placing)
            {
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                transform.position = Vector3.Lerp(_startPos, _targetPos, eased);

                float bounceScale = t < 0.7f
                    ? Mathf.Lerp(0.45f, 1.12f, t / 0.7f)
                    : Mathf.Lerp(1.12f, 1f, (t - 0.7f) / 0.3f);
                transform.localScale = _baseScale * bounceScale;

                if (t >= 1f)
                {
                    transform.position = _targetPos;
                    transform.localScale = _baseScale;
                    _state = MotionState.Idle;
                }
            }
            else if (_state == MotionState.Flying)
            {
                Vector3 endPos = _flyReceiver != null
                    ? _flyReceiver.TransformPoint(_flyLocalOffset)
                    : _startPos;

                float eased = t * t * (3f - 2f * t);
                Vector3 pos = Vector3.Lerp(_startPos, endPos, eased);
                pos.y += Mathf.Sin(t * Mathf.PI) * 1.15f;
                transform.position = pos;
                transform.Rotate(0f, 360f * Time.deltaTime, 0f, Space.World);
                transform.localScale = _baseScale * Mathf.Lerp(1f, 0.35f, eased);

                if (t >= 1f)
                {
                    Action callback = _onArrived;
                    _onArrived = null;
                    _flyReceiver = null;
                    _state = MotionState.Idle;
                    transform.localScale = _baseScale;

                    callback?.Invoke();

                    if (_pool != null)
                    {
                        _pool.Release(this);
                    }
                    else
                    {
                        gameObject.SetActive(false);
                    }
                }
            }
        }

        private static void DestroyImmediateSafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
