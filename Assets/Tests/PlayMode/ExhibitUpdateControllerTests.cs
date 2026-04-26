using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ARMuseum.Controller;
using ARMuseum.Model;
using ARMuseum.Service;

namespace ARMuseum.Tests.PlayMode
{
    // TC-EUC = Test Case - ExhibitUpdateController
    // These tests exercise the synchronous parts of ExhibitUpdateController.
    // CheckAndPrepareUpdate involves live HTTP calls (APIManager) and is
    // covered in the End-to-End / Integration test suite instead.
    public class ExhibitUpdateControllerTests
    {
        private GameObject _dbGo;
        private GameObject _controllerGo;
        private LocalDatabase _db;
        private ExhibitUpdateController _controller;

        private const string TestId = "test_marker";

        // ── Helpers ───────────────────────────────────────────────────────────

        private ExhibitData MakeSampleExhibit(string updatedAt = "2024-01-01T00:00:00Z") =>
            new ExhibitData
            {
                targetId     = TestId,
                title        = "Test Exhibit",
                introduction = "Sample intro",
                images       = new System.Collections.Generic.List<string>(),
                updatedAt    = updatedAt
            };

        [SetUp]
        public void SetUp()
        {
            // DestroyImmediate any leftover singletons from a previous test so the
            // new instances become the authoritative Instance references.
            if (LocalDatabase.Instance != null)
                Object.DestroyImmediate(LocalDatabase.Instance.gameObject);
            if (ExhibitUpdateController.Instance != null)
                Object.DestroyImmediate(ExhibitUpdateController.Instance.gameObject);

            _dbGo = new GameObject("LocalDatabase");
            _db   = _dbGo.AddComponent<LocalDatabase>();

            _controllerGo = new GameObject("ExhibitUpdateController");
            _controller   = _controllerGo.AddComponent<ExhibitUpdateController>();
        }

        [TearDown]
        public void TearDown()
        {
            LocalDatabase.Instance?.DeleteExhibit(TestId);
            LocalDatabase.Instance?.DeletePending(TestId);
            if (_dbGo != null)         Object.DestroyImmediate(_dbGo);
            if (_controllerGo != null) Object.DestroyImmediate(_controllerGo);
        }

        // ── ApplyUpdate ───────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_EUC_01_ApplyUpdate_NoPending_ReturnsFalse()
        {
            yield return null;
            bool result = _controller.ApplyUpdate(TestId, out ExhibitData data);
            Assert.IsFalse(result);
            Assert.IsNull(data);
        }

        [UnityTest]
        public IEnumerator TC_EUC_02_ApplyUpdate_WithPending_ReturnsTrue()
        {
            _db.SaveToPending(TestId, MakeSampleExhibit());
            yield return null;

            bool result = _controller.ApplyUpdate(TestId, out _);
            Assert.IsTrue(result);
        }

        [UnityTest]
        public IEnumerator TC_EUC_03_ApplyUpdate_WithPending_ReturnsCorrectData()
        {
            var original = MakeSampleExhibit("2024-06-15T00:00:00Z");
            _db.SaveToPending(TestId, original);
            yield return null;

            _controller.ApplyUpdate(TestId, out ExhibitData result);

            Assert.AreEqual(original.title,     result.title);
            Assert.AreEqual(original.updatedAt, result.updatedAt);
        }

        [UnityTest]
        public IEnumerator TC_EUC_04_ApplyUpdate_PendingRemovedAfterApply()
        {
            _db.SaveToPending(TestId, MakeSampleExhibit());
            yield return null;

            _controller.ApplyUpdate(TestId, out _);
            yield return null;

            Assert.IsFalse(_db.HasPending(TestId));
        }

        [UnityTest]
        public IEnumerator TC_EUC_05_ApplyUpdate_ExhibitExistsAfterApply()
        {
            _db.SaveToPending(TestId, MakeSampleExhibit());
            yield return null;

            _controller.ApplyUpdate(TestId, out _);
            yield return null;

            Assert.IsTrue(_db.HasExhibit(TestId));
        }

        [UnityTest]
        public IEnumerator TC_EUC_06_ApplyUpdate_OldExhibitReplacedByNewData()
        {
            // save an old version to exhibits
            _db.SaveExhibit(TestId, MakeSampleExhibit("2024-01-01T00:00:00Z"));
            // save a newer version to pending
            _db.SaveToPending(TestId, MakeSampleExhibit("2024-12-31T00:00:00Z"));
            yield return null;

            _controller.ApplyUpdate(TestId, out _);
            yield return null;

            _db.TryGetExhibit(TestId, out ExhibitData stored);
            Assert.AreEqual("2024-12-31T00:00:00Z", stored.updatedAt);
        }

        // ── ApplyPendingIfExists ──────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_EUC_07_ApplyPendingIfExists_NoPending_DoesNotThrow()
        {
            yield return null;
            Assert.DoesNotThrow(() => _controller.ApplyPendingIfExists(TestId));
        }

        [UnityTest]
        public IEnumerator TC_EUC_08_ApplyPendingIfExists_WithPending_MovesToExhibits()
        {
            _db.SaveToPending(TestId, MakeSampleExhibit());
            yield return null;

            _controller.ApplyPendingIfExists(TestId);
            yield return null;

            Assert.IsTrue(_db.HasExhibit(TestId));
            Assert.IsFalse(_db.HasPending(TestId));
        }

        [UnityTest]
        public IEnumerator TC_EUC_09_ApplyPendingIfExists_EmptyId_DoesNotThrow()
        {
            yield return null;
            Assert.DoesNotThrow(() => _controller.ApplyPendingIfExists(""));
        }

        [UnityTest]
        public IEnumerator TC_EUC_10_ApplyUpdate_CalledTwice_SecondCallReturnsFalse()
        {
            _db.SaveToPending(TestId, MakeSampleExhibit());
            yield return null;

            _controller.ApplyUpdate(TestId, out _); // first call — succeeds
            bool second = _controller.ApplyUpdate(TestId, out _); // pending is gone now
            Assert.IsFalse(second);
        }
    }
}
