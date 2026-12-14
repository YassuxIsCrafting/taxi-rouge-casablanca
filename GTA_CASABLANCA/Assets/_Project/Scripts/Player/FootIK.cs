using UnityEngine;

namespace GTA.Player
{
    /// <summary>
    /// Humanoid foot IK: plants each foot on the real ground (kerbs, stairs, slopes of the OSM terrain) and lowers
    /// the pelvis when one foot must reach down. Keeps the animated foot lift, so walking/running swings are preserved;
    /// fades out with speed and while airborne. Needs "IK Pass" on the Animator layer.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class FootIK : MonoBehaviour
    {
        [SerializeField] PlayerCharacterController controller;
        [SerializeField] LayerMask groundMask = ~0;
        [SerializeField] float rayAbove = 0.5f;
        [SerializeField] float rayBelow = 0.75f;
        [SerializeField] float maxStepOffset = 0.45f;
        [SerializeField] float fadeOutSpeed = 3.5f;   // m/s at which IK is fully off (running)
        [SerializeField] float pelvisLerp = 10f;
        [SerializeField, Range(0, 1)] float footRotationWeight = 0.85f;

        Animator _animator;
        float _pelvisOffset, _weight;

        public float PelvisOffset => _pelvisOffset;
        public float Weight => _weight;
        public bool LeftPlanted { get; private set; }
        public bool RightPlanted { get; private set; }

        void Awake()
        {
            _animator = GetComponent<Animator>();
            if (controller == null) controller = GetComponentInParent<PlayerCharacterController>();
        }

        void OnAnimatorIK(int layerIndex)
        {
            bool grounded = controller == null || (controller.IsGrounded && controller.GroundReady);
            float speed = controller != null ? controller.HorizontalSpeed : 0f;
            float targetWeight = grounded ? Mathf.Clamp01(1f - speed / fadeOutSpeed) : 0f;
            _weight = Mathf.MoveTowards(_weight, targetWeight, Time.deltaTime * 6f);

            float offL = 0f, offR = 0f;
            LeftPlanted = Solve(AvatarIKGoal.LeftFoot, ref offL);
            RightPlanted = Solve(AvatarIKGoal.RightFoot, ref offR);

            float pelvisTarget = Mathf.Min(0f, Mathf.Min(offL, offR)) * _weight;
            _pelvisOffset = Mathf.Lerp(_pelvisOffset, pelvisTarget, 1f - Mathf.Exp(-pelvisLerp * Time.deltaTime));
            _animator.bodyPosition += Vector3.up * _pelvisOffset;
        }

        bool Solve(AvatarIKGoal goal, ref float offset)
        {
            Vector3 foot = _animator.GetIKPosition(goal);   // animated ankle position
            float liftAboveRoot = foot.y - transform.position.y; // keeps the animation's own foot lift
            if (_weight <= 0.001f || !Physics.Raycast(foot + Vector3.up * rayAbove, Vector3.down, out var hit,
                    rayAbove + rayBelow, groundMask, QueryTriggerInteraction.Ignore))
            {
                _animator.SetIKPositionWeight(goal, 0f);
                _animator.SetIKRotationWeight(goal, 0f);
                return false;
            }
            Vector3 target = new Vector3(foot.x, hit.point.y + liftAboveRoot, foot.z);
            offset = target.y - foot.y;
            if (Mathf.Abs(offset) > maxStepOffset) { offset = 0f; return false; }
            _animator.SetIKPositionWeight(goal, _weight);
            _animator.SetIKPosition(goal, target);
            _animator.SetIKRotationWeight(goal, _weight * footRotationWeight);
            _animator.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, hit.normal) * _animator.GetIKRotation(goal));
            return true;
        }
    }
}
