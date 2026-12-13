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
            _player = Object.FindFirstObjectByType<PlayerCharacterController>();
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
    }
}
