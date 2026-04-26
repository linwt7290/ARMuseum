using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ARMuseum.Controller;
using ARMuseum.Model;
using ARMuseum.View;

namespace ARMuseum.Tests.PlayMode
{
    // TC-HC = Test Case - HotspotController
    // HotspotView needs a GameObject with the component; we create a minimal one per test.
    public class HotspotControllerTests
    {
        private GameObject _go;
        private HotspotController _controller;

        // ── Setup / Teardown ──────────────────────────────────────────────────

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Hotspot");

            // HotspotView depends on no serialized fields being mandatory at runtime
            _go.AddComponent<HotspotView>();
            _controller = _go.AddComponent<HotspotController>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_go);
        }

        // ── Initialize ────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_HC_01_Initialize_NoCache_StateIsGray()
        {
            _controller.Initialize("marker1", hasLocalCache: false);
            yield return null;
            Assert.AreEqual(HotspotState.Gray, _controller.CurrentState);
        }

        [UnityTest]
        public IEnumerator TC_HC_02_Initialize_WithCache_StateIsGreen()
        {
            _controller.Initialize("marker1", hasLocalCache: true);
            yield return null;
            Assert.AreEqual(HotspotState.Green, _controller.CurrentState);
        }

        [UnityTest]
        public IEnumerator TC_HC_03_Initialize_StoresMarkerId()
        {
            _controller.Initialize("exhibit_99");
            yield return null;
            Assert.AreEqual("exhibit_99", _controller.MarkerId);
        }

        // ── State transitions ─────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_HC_04_SetDownloading_StateBecomesDownloading()
        {
            _controller.Initialize("marker1");
            _controller.SetDownloading();
            yield return null;
            Assert.AreEqual(HotspotState.Downloading, _controller.CurrentState);
        }

        [UnityTest]
        public IEnumerator TC_HC_05_SetDownloadComplete_StateBecomesGreen()
        {
            _controller.Initialize("marker1");
            _controller.SetDownloading();
            _controller.SetDownloadComplete();
            yield return null;
            Assert.AreEqual(HotspotState.Green, _controller.CurrentState);
        }

        [UnityTest]
        public IEnumerator TC_HC_06_SetDownloadComplete_HasLocalCacheBecomesTrue()
        {
            _controller.Initialize("marker1", hasLocalCache: false);
            _controller.SetDownloadComplete();
            yield return null;
            Assert.IsTrue(_controller.HasLocalCache);
        }

        [UnityTest]
        public IEnumerator TC_HC_07_SetDownloadFailed_StateBecomesRed()
        {
            _controller.Initialize("marker1");
            _controller.SetDownloading();
            _controller.SetDownloadFailed();
            yield return null;
            Assert.AreEqual(HotspotState.Red, _controller.CurrentState);
        }

        [UnityTest]
        public IEnumerator TC_HC_08_ResetToInitialState_NoCache_GoesBackToGray()
        {
            _controller.Initialize("marker1", hasLocalCache: false);
            _controller.SetDownloadFailed(); // now Red
            _controller.ResetToInitialState();
            yield return null;
            Assert.AreEqual(HotspotState.Gray, _controller.CurrentState);
        }

        [UnityTest]
        public IEnumerator TC_HC_09_ResetToInitialState_WithCache_GoesBackToGreen()
        {
            _controller.Initialize("marker1", hasLocalCache: true);
            _controller.SetDownloadFailed(); // now Red
            _controller.ResetToInitialState();
            yield return null;
            Assert.AreEqual(HotspotState.Green, _controller.CurrentState);
        }

        // ── HandleClick — event firing ────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_HC_10_Click_GrayState_FiresOnRequestDownload()
        {
            _controller.Initialize("marker1", hasLocalCache: false);
            string receivedId = null;
            _controller.OnRequestDownload += id => receivedId = id;

            _controller.HandleClick();
            yield return null;

            Assert.AreEqual("marker1", receivedId);
        }

        [UnityTest]
        public IEnumerator TC_HC_11_Click_GrayState_FiresOnHotspotClicked()
        {
            _controller.Initialize("marker1", hasLocalCache: false);
            string receivedId = null;
            _controller.OnHotspotClicked += id => receivedId = id;

            _controller.HandleClick();
            yield return null;

            Assert.AreEqual("marker1", receivedId);
        }

        [UnityTest]
        public IEnumerator TC_HC_12_Click_GreenState_FiresOnHotspotClicked()
        {
            _controller.Initialize("marker1", hasLocalCache: true);
            string receivedId = null;
            _controller.OnHotspotClicked += id => receivedId = id;

            _controller.HandleClick();
            yield return null;

            Assert.AreEqual("marker1", receivedId);
        }

        [UnityTest]
        public IEnumerator TC_HC_13_Click_GreenState_DoesNotFireOnRequestDownload()
        {
            _controller.Initialize("marker1", hasLocalCache: true);
            bool fired = false;
            _controller.OnRequestDownload += _ => fired = true;

            _controller.HandleClick();
            yield return null;

            Assert.IsFalse(fired);
        }

        [UnityTest]
        public IEnumerator TC_HC_14_Click_RedState_FiresOnRequestDownload()
        {
            _controller.Initialize("marker1");
            _controller.SetDownloadFailed();
            string receivedId = null;
            _controller.OnRequestDownload += id => receivedId = id;

            _controller.HandleClick();
            yield return null;

            Assert.AreEqual("marker1", receivedId);
        }

        [UnityTest]
        public IEnumerator TC_HC_15_Click_DownloadingState_DoesNotFireAnyEvent()
        {
            _controller.Initialize("marker1");
            _controller.SetDownloading();
            bool downloadFired = false;
            bool clickFired    = false;
            _controller.OnRequestDownload += _ => downloadFired = true;
            _controller.OnHotspotClicked  += _ => clickFired    = true;

            _controller.HandleClick();
            yield return null;

            Assert.IsFalse(downloadFired);
            Assert.IsFalse(clickFired);
        }
    }
}
