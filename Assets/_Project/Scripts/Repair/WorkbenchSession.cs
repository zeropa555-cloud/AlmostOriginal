// ============================================================================
// Almost Original: Fake & Flip Simulator · WorkbenchSession.cs
// Mekanik: Tezgâhta çalışırken ortak işler: oyuncuyu kilitle, imleci aç, kamerayı ürüne yaklaştır;
//          bitince geri al.
// Neden:   Tamir, söküm ve çakma mini oyunları aynı kamera/girdi kurulumunu tekrar yazmasın diye.
// ============================================================================

using AlmostOriginal.Interaction;
using AlmostOriginal.Player;
using UnityEngine;

namespace AlmostOriginal.Repair
{
    /// <summary>
    /// Tezgâhta çalışırken ortak işler: oyuncuyu kilitle, imleci aç, kamerayı ürünün üstüne yaklaştır;
    /// bitince her şeyi geri al. Tamir ve sahte yapma mini oyunları bunu kullanır.
    /// </summary>
    public sealed class WorkbenchSession
    {
        private readonly FirstPersonController _player;
        private readonly Interactor _interactor;
        private readonly Transform _cam;
        private readonly float _height;
        private readonly float _back;
        private readonly float _moveSeconds;

        private Vector3 _savedLocalPos;
        private Quaternion _savedLocalRot;
        private Vector3 _fromPos, _toPos;
        private Quaternion _fromRot, _toRot;
        private float _t;

        public bool Active { get; private set; }

        public WorkbenchSession(FirstPersonController player, Interactor interactor, float heightM, float backM, float moveSeconds)
        {
            _player = player;
            _interactor = interactor;
            _cam = interactor != null ? interactor.ViewTransform : null;
            _height = heightM;
            _back = backM;
            _moveSeconds = Mathf.Max(0.01f, moveSeconds);
        }

        public bool IsValid => _player != null && _interactor != null && _cam != null;

        public void Enter(Transform target)
        {
            _player.InputLocked = true;
            _interactor.ClearPrompt();
            _interactor.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _savedLocalPos = _cam.localPosition;
            _savedLocalRot = _cam.localRotation;
            Vector3 flatForward = Vector3.ProjectOnPlane(_cam.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = _cam.up;
            flatForward.Normalize();
            Vector3 focus = target.position + Vector3.up * 0.05f;
            _fromPos = _cam.position;
            _fromRot = _cam.rotation;
            _toPos = focus + Vector3.up * _height - flatForward * _back;
            _toRot = Quaternion.LookRotation(focus - _toPos, Vector3.up);
            _t = 0f;
            Active = true;
        }

        /// <summary>LateUpdate'te çağrılır: kamerayı yumuşakça hedefe taşır.</summary>
        public void Tick(float deltaTime)
        {
            if (!Active) return;
            _t = Mathf.Min(1f, _t + deltaTime / _moveSeconds);
            float s = Mathf.SmoothStep(0f, 1f, _t);
            _cam.SetPositionAndRotation(Vector3.Lerp(_fromPos, _toPos, s), Quaternion.Slerp(_fromRot, _toRot, s));
        }

        public void Exit()
        {
            if (!Active) return;
            Active = false;
            _cam.localPosition = _savedLocalPos;
            _cam.localRotation = _savedLocalRot;
            _player.InputLocked = false;
            _interactor.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
