using NUnit.Framework;
using UnityEngine;
using ARMuseum.Model;

namespace ARMuseum.Tests.EditMode
{
    // TC-HM = Test Case - HotspotModel
    public class HotspotModelTests
    {
        // ── Constructor ──────────────────────────────────────────────────────

        [Test]
        public void TC_HM_01_Constructor_NoCache_InitialStateIsGray()
        {
            var model = new HotspotModel("marker1", hasLocalCache: false);
            Assert.AreEqual(HotspotState.Gray, model.State);
        }

        [Test]
        public void TC_HM_02_Constructor_WithCache_InitialStateIsGreen()
        {
            var model = new HotspotModel("marker1", hasLocalCache: true);
            Assert.AreEqual(HotspotState.Green, model.State);
        }

        [Test]
        public void TC_HM_03_Constructor_MarkerIdIsStored()
        {
            var model = new HotspotModel("exhibit_42");
            Assert.AreEqual("exhibit_42", model.MarkerId);
        }

        [Test]
        public void TC_HM_04_Constructor_InitialProgressIsZero()
        {
            var model = new HotspotModel("marker1");
            Assert.AreEqual(0f, model.DownloadProgress);
        }

        // ── SetState ─────────────────────────────────────────────────────────

        [Test]
        public void TC_HM_05_SetState_ChangesState()
        {
            var model = new HotspotModel("marker1");
            model.SetState(HotspotState.Downloading);
            Assert.AreEqual(HotspotState.Downloading, model.State);
        }

        [Test]
        public void TC_HM_06_SetState_FiresOnStateChangedEvent()
        {
            var model = new HotspotModel("marker1");
            HotspotState? received = null;
            model.OnStateChanged += s => received = s;

            model.SetState(HotspotState.Red);

            Assert.AreEqual(HotspotState.Red, received);
        }

        [Test]
        public void TC_HM_07_SetState_SameState_DoesNotFireEvent()
        {
            var model = new HotspotModel("marker1", hasLocalCache: false); // starts Gray
            int callCount = 0;
            model.OnStateChanged += _ => callCount++;

            model.SetState(HotspotState.Gray); // same state

            Assert.AreEqual(0, callCount);
        }

        [Test]
        public void TC_HM_08_SetState_AllStatesReachable()
        {
            var model = new HotspotModel("marker1");

            foreach (HotspotState state in System.Enum.GetValues(typeof(HotspotState)))
            {
                // force a different state first so the transition always fires
                model.SetState(state == HotspotState.Gray ? HotspotState.Hidden : HotspotState.Gray);
                model.SetState(state);
                Assert.AreEqual(state, model.State);
            }
        }

        // ── SetDownloadProgress ───────────────────────────────────────────────

        [Test]
        public void TC_HM_09_SetDownloadProgress_StoresValue()
        {
            var model = new HotspotModel("marker1");
            model.SetDownloadProgress(0.5f);
            Assert.AreEqual(0.5f, model.DownloadProgress, 0.0001f);
        }

        [Test]
        public void TC_HM_10_SetDownloadProgress_ClampsAboveOne()
        {
            var model = new HotspotModel("marker1");
            model.SetDownloadProgress(2f);
            Assert.AreEqual(1f, model.DownloadProgress, 0.0001f);
        }

        [Test]
        public void TC_HM_11_SetDownloadProgress_ClampsBelowZero()
        {
            var model = new HotspotModel("marker1");
            model.SetDownloadProgress(-0.5f);
            Assert.AreEqual(0f, model.DownloadProgress, 0.0001f);
        }

        [Test]
        public void TC_HM_12_SetDownloadProgress_FiresOnProgressChangedEvent()
        {
            var model = new HotspotModel("marker1");
            float? received = null;
            model.OnProgressChanged += p => received = p;

            model.SetDownloadProgress(0.75f);

            Assert.AreEqual(0.75f, received, 0.0001f);
        }

        // ── SetHasLocalCache ──────────────────────────────────────────────────

        [Test]
        public void TC_HM_13_SetHasLocalCache_True_UpdatesFlag()
        {
            var model = new HotspotModel("marker1", hasLocalCache: false);
            model.SetHasLocalCache(true);
            Assert.IsTrue(model.HasLocalCache);
        }

        [Test]
        public void TC_HM_14_SetHasLocalCache_True_WhenGray_FlipsToGreen()
        {
            var model = new HotspotModel("marker1", hasLocalCache: false); // starts Gray
            model.SetHasLocalCache(true);
            Assert.AreEqual(HotspotState.Green, model.State);
        }

        [Test]
        public void TC_HM_15_SetHasLocalCache_True_WhenAlreadyGreen_StaysGreen()
        {
            var model = new HotspotModel("marker1", hasLocalCache: true); // starts Green
            model.SetHasLocalCache(true);
            Assert.AreEqual(HotspotState.Green, model.State);
        }

        [Test]
        public void TC_HM_16_SetHasLocalCache_False_DoesNotChangeState()
        {
            var model = new HotspotModel("marker1", hasLocalCache: true); // starts Green
            model.SetHasLocalCache(false);
            // state should stay Green — SetHasLocalCache(false) doesn't force a state change
            Assert.AreEqual(HotspotState.Green, model.State);
        }

        // ── GetCurrentColor ───────────────────────────────────────────────────

        [Test]
        public void TC_HM_17_GetCurrentColor_GrayState_ReturnsGrayColor()
        {
            var model = new HotspotModel("marker1", hasLocalCache: false);
            Assert.AreEqual(HotspotModel.GrayColor, model.GetCurrentColor());
        }

        [Test]
        public void TC_HM_18_GetCurrentColor_GreenState_ReturnsGreenColor()
        {
            var model = new HotspotModel("marker1", hasLocalCache: true);
            Assert.AreEqual(HotspotModel.GreenColor, model.GetCurrentColor());
        }

        [Test]
        public void TC_HM_19_GetCurrentColor_RedState_ReturnsRedColor()
        {
            var model = new HotspotModel("marker1");
            model.SetState(HotspotState.Red);
            Assert.AreEqual(HotspotModel.RedColor, model.GetCurrentColor());
        }

        [Test]
        public void TC_HM_20_GetCurrentColor_DownloadingState_ReturnsGrayColor()
        {
            var model = new HotspotModel("marker1");
            model.SetState(HotspotState.Downloading);
            Assert.AreEqual(HotspotModel.GrayColor, model.GetCurrentColor());
        }
    }
}
