using UnityEngine;

namespace NumberLink.UI
{
    /// <summary>
    /// Attached to a cell's Visual child object. Reads coordinates from parent IGridCell
    /// and animates only this Transform's localPosition, localScale, and localRotation
    /// in response to GameEvents.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CellFeedback : MonoBehaviour
    {
        [Header("Bridge Rejected Shake")]
        [SerializeField, Min(0.05f)] private float _shakeDuration = 0.25f;
        [Tooltip("Shake amplitude as a fraction of the cell SpriteRenderer width.")]
        [SerializeField, Min(0f)] private float _shakeAmplitudeRatio = 0.12f;
        [Tooltip("Fallback shake amplitude in local units when no SpriteRenderer is found.")]
        [SerializeField, Min(0f)] private float _shakeAmplitude = 0.14f;
        [SerializeField, Min(1f)] private float _shakeOscillations = 3f;

        [Header("Cell Completed Pop")]
        [SerializeField, Min(0.05f)] private float _completeDuration = 0.15f;
        [SerializeField, Min(1f)] private float _completeScale = 1.14f;
        [SerializeField] private float _completeRotationAngle = 7f;

        private IGridCell _gridCell;
        private SpriteRenderer _spriteRenderer;

        private bool _baseTransformCached;
        private Vector3 _baseLocalPosition;
        private Vector3 _baseLocalScale = Vector3.one;
        private Quaternion _baseLocalRotation = Quaternion.identity;

        private bool _isShaking;
        private float _shakeElapsed;
        private float _activeShakeAmplitude;

        private bool _isCompleting;
        private float _completeElapsed;

        private void Awake()
        {
            CacheBaseTransform();
            ResolveGridCell();
            ResolveSpriteRenderer();
        }

        private void OnEnable()
        {
            CacheBaseTransform();
            ResolveGridCell();
            ResolveSpriteRenderer();

            GameEvents.BridgeRejected += HandleBridgeRejected;
            GameEvents.CellCompleted += HandleCellCompleted;
        }

        private void OnDisable()
        {
            GameEvents.BridgeRejected -= HandleBridgeRejected;
            GameEvents.CellCompleted -= HandleCellCompleted;

            StopAllAnimationsAndRestore();
        }

        private void Update()
        {
            if (!_isShaking && !_isCompleting)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;

            if (_isShaking)
            {
                _shakeElapsed += dt;
                float duration = Mathf.Max(0.05f, _shakeDuration);

                if (_shakeElapsed >= duration)
                {
                    _isShaking = false;
                    _shakeElapsed = 0f;
                    transform.localPosition = _baseLocalPosition;
                }
                else
                {
                    float t = _shakeElapsed / duration;
                    float damping = 1f - t;
                    float offsetX = Mathf.Sin(t * _shakeOscillations * Mathf.PI * 2f) * damping * _activeShakeAmplitude;
                    transform.localPosition = _baseLocalPosition + new Vector3(offsetX, 0f, 0f);
                }
            }

            if (_isCompleting)
            {
                _completeElapsed += dt;
                float duration = Mathf.Max(0.05f, _completeDuration);

                if (_completeElapsed >= duration)
                {
                    _isCompleting = false;
                    _completeElapsed = 0f;
                    transform.localScale = _baseLocalScale;
                    transform.localRotation = _baseLocalRotation;
                }
                else
                {
                    float t = _completeElapsed / duration;
                    float pulse = Mathf.Sin(t * Mathf.PI);
                    float scaleFactor = Mathf.Lerp(1f, Mathf.Max(1f, _completeScale), pulse);
                    float angle = _completeRotationAngle * pulse;

                    transform.localScale = _baseLocalScale * scaleFactor;
                    transform.localRotation = _baseLocalRotation * Quaternion.Euler(0f, 0f, angle);
                }
            }
        }

        private void CacheBaseTransform()
        {
            if (_baseTransformCached)
            {
                return;
            }

            _baseLocalPosition = transform.localPosition;
            _baseLocalScale = transform.localScale;
            _baseLocalRotation = transform.localRotation;
            _baseTransformCached = true;
        }

        private void ResolveGridCell()
        {
            if (_gridCell != null && !(_gridCell is Object unityObj && unityObj == null))
            {
                return;
            }

            _gridCell = GetComponentInParent<IGridCell>();
        }

        private void ResolveSpriteRenderer()
        {
            if (_spriteRenderer != null)
            {
                return;
            }

            _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private float ResolveShakeAmplitude()
        {
            ResolveSpriteRenderer();
            if (_spriteRenderer != null && TryGetSpriteWidth(_spriteRenderer, out float width))
            {
                return width * Mathf.Max(0f, _shakeAmplitudeRatio);
            }

            return Mathf.Max(0f, _shakeAmplitude);
        }

        private bool TryGetSpriteWidth(SpriteRenderer spriteRenderer, out float width)
        {
            float localWidth = spriteRenderer.drawMode == SpriteDrawMode.Simple
                ? (spriteRenderer.sprite != null ? spriteRenderer.sprite.bounds.size.x : 0f)
                : spriteRenderer.size.x;

            if (localWidth <= 0f)
            {
                width = 0f;
                return false;
            }

            float scaleX = Mathf.Abs(_baseLocalScale.x);
            Transform current = spriteRenderer.transform;
            while (current != null && current != transform)
            {
                scaleX *= Mathf.Abs(current.localScale.x);
                current = current.parent;
            }

            width = localWidth * scaleX;
            return width > 0f;
        }

        private bool IsOwnCell(int row, int col)
        {
            ResolveGridCell();
            return _gridCell != null && _gridCell.Row == row && _gridCell.Column == col;
        }

        private void HandleBridgeRejected(int row, int col, BridgeRejectReason reason)
        {
            if (!isActiveAndEnabled || !IsOwnCell(row, col))
            {
                return;
            }

            CacheBaseTransform();
            _activeShakeAmplitude = ResolveShakeAmplitude();
            _shakeElapsed = 0f;
            _isShaking = true;
        }

        private void HandleCellCompleted(int row, int col)
        {
            if (!isActiveAndEnabled || !IsOwnCell(row, col))
            {
                return;
            }

            CacheBaseTransform();
            _completeElapsed = 0f;
            _isCompleting = true;
        }

        private void StopAllAnimationsAndRestore()
        {
            _isShaking = false;
            _shakeElapsed = 0f;
            _isCompleting = false;
            _completeElapsed = 0f;

            if (_baseTransformCached)
            {
                transform.localPosition = _baseLocalPosition;
                transform.localScale = _baseLocalScale;
                transform.localRotation = _baseLocalRotation;
            }
        }
    }
}
