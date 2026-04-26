using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ARMuseum.Service;
using ARMuseum.Model;

namespace ARMuseum.Tests.PlayMode
{
    // TC-INT = Test Case - Integration
    // These tests make real HTTP calls to the deployed Railway backend.
    // Requires network access. Run separately from unit tests.
    public class APIManagerIntegrationTests
    {
        // ── Config ────────────────────────────────────────────────────────────

        private const string BaseURL       = "https://web-app-production-a5fe.up.railway.app";
        private const string ValidId       = "35446e449d404e18a0a425f05bd893e7"; // "NGRM Locomotives"
        private const string ValidTitle    = "NGRM Locomotives";
        private const string ValidId2      = "82784d2f44e848f696016e65416a12d9"; // "The Man Who Created 'Thomas'"
        private const string InvalidId     = "nonexistent_marker_000000000000000";
        private const float  NetworkTimeout = 10f; // seconds to wait for a response

        private GameObject _apiGo;
        private APIManager _api;

        // ── Setup / Teardown ──────────────────────────────────────────────────

        [SetUp]
        public void SetUp()
        {
            if (APIManager.Instance != null)
                Object.DestroyImmediate(APIManager.Instance.gameObject);

            _apiGo = new GameObject("APIManager");
            _api   = _apiGo.AddComponent<APIManager>();

            // Inject the production URL into the private serialized field
            typeof(APIManager)
                .GetField("baseURL", BindingFlags.NonPublic | BindingFlags.Instance)
                ?.SetValue(_api, BaseURL);
        }

        [TearDown]
        public void TearDown()
        {
            if (_apiGo != null) Object.DestroyImmediate(_apiGo);
        }

        // ── Helper ────────────────────────────────────────────────────────────

        // Waits until done flag is set or timeout is reached
        private IEnumerator WaitForResult(System.Func<bool> isDone)
        {
            float elapsed = 0f;
            while (!isDone() && elapsed < NetworkTimeout)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        // ── GET /check ────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_INT_01_CheckUpdatedAt_ValidId_ReturnsTimestamp()
        {
            string result = null;
            string error  = null;

            _api.CheckUpdatedAt(ValidId, ts => result = ts, err => error = err);
            yield return WaitForResult(() => result != null || error != null);

            Assert.IsNull(error, $"Unexpected error: {error}");
            Assert.IsNotNull(result);
            Assert.IsNotEmpty(result);
        }

        [UnityTest]
        public IEnumerator TC_INT_02_CheckUpdatedAt_InvalidId_ReturnsError()
        {
            string result = null;
            string error  = null;

            _api.CheckUpdatedAt(InvalidId, ts => result = ts, err => error = err);
            yield return WaitForResult(() => result != null || error != null);

            Assert.IsNotNull(error);
        }

        // ── GET /get ──────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_INT_03_GetExhibitData_ValidId_ReturnsCorrectTitle()
        {
            ExhibitData data = null;
            string error     = null;

            _api.GetExhibitData(ValidId, d => data = d, err => error = err);
            yield return WaitForResult(() => data != null || error != null);

            Assert.IsNull(error, $"Unexpected error: {error}");
            Assert.IsNotNull(data);
            Assert.AreEqual(ValidTitle, data.title);
        }

        [UnityTest]
        public IEnumerator TC_INT_04_GetExhibitData_ValidId_HasImages()
        {
            ExhibitData data = null;
            string error     = null;

            _api.GetExhibitData(ValidId, d => data = d, err => error = err);
            yield return WaitForResult(() => data != null || error != null);

            Assert.IsNull(error, $"Unexpected error: {error}");
            Assert.IsNotNull(data.images);
            Assert.Greater(data.images.Count, 0);
        }

        [UnityTest]
        public IEnumerator TC_INT_05_GetExhibitData_ValidId_HasIntroduction()
        {
            ExhibitData data = null;
            string error     = null;

            _api.GetExhibitData(ValidId, d => data = d, err => error = err);
            yield return WaitForResult(() => data != null || error != null);

            Assert.IsNull(error, $"Unexpected error: {error}");
            Assert.IsFalse(string.IsNullOrEmpty(data.introduction));
        }

        [UnityTest]
        public IEnumerator TC_INT_06_GetExhibitData_ValidId_TargetIdMatches()
        {
            ExhibitData data = null;
            string error     = null;

            _api.GetExhibitData(ValidId, d => data = d, err => error = err);
            yield return WaitForResult(() => data != null || error != null);

            Assert.IsNull(error, $"Unexpected error: {error}");
            Assert.AreEqual(ValidId, data.targetId);
        }

        [UnityTest]
        public IEnumerator TC_INT_07_GetExhibitData_InvalidId_ReturnsError()
        {
            ExhibitData data = null;
            string error     = null;

            _api.GetExhibitData(InvalidId, d => data = d, err => error = err);
            yield return WaitForResult(() => data != null || error != null);

            Assert.IsNotNull(error);
        }

        [UnityTest]
        public IEnumerator TC_INT_08_GetExhibitData_SecondExhibit_ReturnsCorrectTitle()
        {
            ExhibitData data = null;
            string error     = null;

            _api.GetExhibitData(ValidId2, d => data = d, err => error = err);
            yield return WaitForResult(() => data != null || error != null);

            Assert.IsNull(error, $"Unexpected error: {error}");
            Assert.AreEqual("The Man Who Created \u2018Thomas\u2019", data.title);
        }

        // ── Full flow: check → fetch → save to pending ────────────────────────

        [UnityTest]
        public IEnumerator TC_INT_09_FullFlow_CheckThenFetch_DataSavedToPending()
        {
            // Also needs LocalDatabase
            if (LocalDatabase.Instance != null)
                Object.DestroyImmediate(LocalDatabase.Instance.gameObject);
            var dbGo = new GameObject("LocalDatabase");
            dbGo.AddComponent<LocalDatabase>();

            string cloudTimestamp = null;
            ExhibitData fetched   = null;
            string error          = null;

            // Step 1: check updatedAt
            _api.CheckUpdatedAt(ValidId, ts => cloudTimestamp = ts, err => error = err);
            yield return WaitForResult(() => cloudTimestamp != null || error != null);
            Assert.IsNull(error, $"Check failed: {error}");

            // Step 2: fetch full data
            _api.GetExhibitData(ValidId, d => fetched = d, err => error = err);
            yield return WaitForResult(() => fetched != null || error != null);
            Assert.IsNull(error, $"Fetch failed: {error}");

            // Step 3: save to pending
            LocalDatabase.Instance.SaveToPending(ValidId, fetched);
            Assert.IsTrue(LocalDatabase.Instance.HasPending(ValidId));

            // Cleanup
            LocalDatabase.Instance.DeletePending(ValidId);
            Object.DestroyImmediate(dbGo);
        }
    }
}
