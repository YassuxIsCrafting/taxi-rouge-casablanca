using System.Collections;
using GTA.Core;
using GTA.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>Loads Player_Test and drives the real Player prefab through walk, run and jump.</summary>
    public class PlayerControllerPlayTests
    {
        PlayerCharacterController _player;
        Animator _animator;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.PlayerTest, LoadSceneMode.Single);
            _player = Object.FindAnyObjectByType<PlayerCharacterController>();
            Assert.That(_player, Is.Not.Null, "Player prefab missing from Player_Test");
            _animator = _player.GetComponentInChildren<Animator>();
            for (int i = 0; i < 60 && !_player.IsGrounded; i++) yield return null;
            Assert.That(_player.GroundReady && _player.IsGrounded, "Player never landed on the test ground");
        }

        [UnityTest]
        public IEnumerator Avatar_IsValidHumanoid()
        {
            Assert.That(_animator.avatar != null && _animator.avatar.isHuman && _animator.avatar.isValid);
            Assert.That(_animator.runtimeAnimatorController, Is.Not.Null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Walk_ThenRun_ReachesConfiguredSpeeds()
        {
            var start = _player.transform.position;
            _player.MoveOverride = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.5f);
            Assert.That(_player.HorizontalSpeed, Is.EqualTo(1.7f).Within(0.15f), "walk speed");
            Assert.That(_animator.GetFloat("Speed"), Is.GreaterThan(1.2f), "animator walk");
            _player.SprintOverride = true;
            yield return new WaitForSeconds(1.5f);
            Assert.That(_player.HorizontalSpeed, Is.EqualTo(5.2f).Within(0.3f), "run speed");
            Assert.That(_animator.GetFloat("Speed"), Is.GreaterThan(4.5f), "animator run");
            Assert.That(Vector3.Distance(start, _player.transform.position), Is.GreaterThan(6f));
            _player.MoveOverride = null; _player.SprintOverride = false;
        }

        [UnityTest]
        public IEnumerator Jump_LeavesGround_PlaysJump_AndLands()
        {
            float y0 = _player.transform.position.y, maxY = y0;
            bool sawJumpState = false, sawAirborne = false;
            _player.RequestJump();
            for (float t = 0; t < 2f; t += Time.deltaTime)
            {
                yield return null;
                maxY = Mathf.Max(maxY, _player.transform.position.y);
                if (!_player.IsGrounded) sawAirborne = true;
                if (_animator.GetCurrentAnimatorStateInfo(0).IsName("Jump") || _animator.GetNextAnimatorStateInfo(0).IsName("Jump")) sawJumpState = true;
            }
            Assert.That(sawAirborne, "never left the ground");
            Assert.That(maxY - y0, Is.EqualTo(1.1f).Within(0.25f), "jump height");
            Assert.That(sawJumpState, "Jump animation state never entered");
            Assert.That(_player.IsGrounded, "did not land");
        }

        [UnityTest]
        public IEnumerator Camera_FollowsPlayer()
        {
            _player.MoveOverride = new Vector2(0f, 1f); _player.SprintOverride = true;
            yield return new WaitForSeconds(2f);
            _player.MoveOverride = null; _player.SprintOverride = false;
            yield return new WaitForSeconds(0.5f);
            float d = Vector3.Distance(Camera.main.transform.position, _player.transform.position + Vector3.up * 1.55f);
            Assert.That(d, Is.InRange(2.5f, 6f), "camera orbit distance");
        }

        [UnityTest]
        public IEnumerator Hands_HaveFingerBones()
        {
            foreach (var b in new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftThumbDistal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightLittleDistal })
                Assert.That(_animator.GetBoneTransform(b), Is.Not.Null, b.ToString());
            yield return null;
        }

        [UnityTest]
        public IEnumerator FootIK_OnRamp_LowersPelvisAndPlantsFeet()
        {
            var ik = _player.GetComponentInChildren<FootIK>();
            Assert.That(ik, Is.Not.Null, "FootIK missing on the model");
            // TEST_Ramp: 15 degree slope at x = -8 (Player_Test). Stand sideways on it so the feet are at different heights.
            _player.Teleport(new Vector3(-8f, 3f, 6f), Quaternion.Euler(0f, 90f, 0f));
            for (int i = 0; i < 90; i++) yield return null;
            Assert.That(_player.IsGrounded, "not grounded on the ramp");
            Assert.That(ik.Weight, Is.GreaterThan(0.9f));
            Assert.That(ik.LeftPlanted && ik.RightPlanted, "both feet should find the ramp");
            Assert.That(ik.PelvisOffset, Is.LessThan(-0.005f), "pelvis should drop to reach the lower foot");
        }

        [UnityTest]
        public IEnumerator Camera_RecentresBehindRunningPlayer()
        {
            var orbit = Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineOrbitalFollow>();
            // Run east on a fixed world heading while the camera starts looking north: it must swing behind (yaw 90).
            orbit.HorizontalAxis.Value = 0f;
            _player.MoveWorldOverride = Vector3.right; _player.SprintOverride = true;
            yield return new WaitForSeconds(4f);
            _player.MoveWorldOverride = null; _player.SprintOverride = false;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(_player.transform.eulerAngles.y, 90f)), Is.LessThan(5f), "player heading");
            float diff = Mathf.Abs(Mathf.DeltaAngle(orbit.HorizontalAxis.Value, _player.transform.eulerAngles.y));
            Assert.That(diff, Is.LessThan(25f), "camera should swing behind the player");
        }
    }
}
