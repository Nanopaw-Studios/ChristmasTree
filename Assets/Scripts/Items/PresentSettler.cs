using UnityEngine;

namespace ChristmasTree
{
    [RequireComponent(typeof(Rigidbody))]
    public class PresentSettler : MonoBehaviour
    {
        private Rigidbody _rb;
        private GrabbableItem _item;
        private float _stillTimer;
        private bool _isSettled;
        private float _baseLinearDamping;
        private float _baseAngularDamping;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _item = GetComponent<GrabbableItem>();
            _baseLinearDamping = _rb.linearDamping;
            _baseAngularDamping = _rb.angularDamping;
        }

        public void ResetSettle()
        {
            _stillTimer = 0f;
            if (_isSettled)
            {
                _isSettled = false;
                _rb.linearDamping = _baseLinearDamping;
                _rb.angularDamping = _baseAngularDamping;
            }
        }

        private void FixedUpdate()
        {
            if (_rb == null || _rb.isKinematic)
            {
                ResetSettle();
                return;
            }

            if (_item != null && _item.State != GrabbableItem.ItemState.Loose)
            {
                ResetSettle();
                return;
            }

            if (_isSettled)
                return;

            if (_rb.linearVelocity.sqrMagnitude < 0.015f && _rb.angularVelocity.sqrMagnitude < 0.02f)
            {
                _stillTimer += Time.fixedDeltaTime;
                if (_stillTimer >= 1.0f)
                {
                    _isSettled = true;
                    _rb.linearDamping = 4f;
                    _rb.angularDamping = 4f;
                    _rb.Sleep();
                }
            }
            else
            {
                _stillTimer = 0f;
            }
        }
    }
}
