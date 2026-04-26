using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ARMuseum.Model;
using ARMuseum.Service;

namespace ARMuseum.Tests.PlayMode
{
    // TC-LD = Test Case - LocalDatabase
    // Each test creates its own LocalDatabase instance on a fresh GameObject and
    // tears it down afterwards so tests remain independent.
    public class LocalDatabaseTests
    {
        private GameObject _go;
        private LocalDatabase _db;

        // ── Helpers ───────────────────────────────────────────────────────────

        private ExhibitData MakeSampleExhibit(string id = "test_marker") =>
            new ExhibitData
            {
                targetId     = id,
                title        = "Test Exhibit",
                introduction = "Sample intro",
                images       = new System.Collections.Generic.List<string> { "http://example.com/img.jpg" },
                updatedAt    = "2024-01-01T00:00:00Z"
            };

        [SetUp]
        public void SetUp()
        {
            // DestroyImmediate any leftover singleton so the new instance becomes
            // the authoritative LocalDatabase.Instance reference.
            if (LocalDatabase.Instance != null)
                Object.DestroyImmediate(LocalDatabase.Instance.gameObject);

            _go = new GameObject("LocalDatabase");
            _db = _go.AddComponent<LocalDatabase>();
        }

        [TearDown]
        public void TearDown()
        {
            string id = "test_marker";
            LocalDatabase.Instance?.DeleteExhibit(id);
            LocalDatabase.Instance?.DeletePending(id);
            if (_go != null) Object.DestroyImmediate(_go);
        }

        // ── SaveExhibit / TryGetExhibit ───────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_LD_01_SaveExhibit_ThenTryGet_ReturnsMatchingData()
        {
            var original = MakeSampleExhibit();
            _db.SaveExhibit("test_marker", original);

            yield return null; // let Unity process one frame

            bool found = _db.TryGetExhibit("test_marker", out ExhibitData loaded);

            Assert.IsTrue(found);
            Assert.AreEqual(original.title,        loaded.title);
            Assert.AreEqual(original.introduction, loaded.introduction);
            Assert.AreEqual(original.updatedAt,    loaded.updatedAt);
        }

        [UnityTest]
        public IEnumerator TC_LD_02_HasExhibit_AfterSave_ReturnsTrue()
        {
            _db.SaveExhibit("test_marker", MakeSampleExhibit());
            yield return null;
            Assert.IsTrue(_db.HasExhibit("test_marker"));
        }

        [UnityTest]
        public IEnumerator TC_LD_03_HasExhibit_WithoutSave_ReturnsFalse()
        {
            yield return null;
            Assert.IsFalse(_db.HasExhibit("nonexistent_marker"));
        }

        [UnityTest]
        public IEnumerator TC_LD_04_TryGetExhibit_WithoutSave_ReturnsFalse()
        {
            yield return null;
            bool found = _db.TryGetExhibit("nonexistent_marker", out ExhibitData data);
            Assert.IsFalse(found);
            Assert.IsNull(data);
        }

        // ── DeleteExhibit ─────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_LD_05_DeleteExhibit_RemovesFile()
        {
            _db.SaveExhibit("test_marker", MakeSampleExhibit());
            yield return null;

            _db.DeleteExhibit("test_marker");
            yield return null;

            Assert.IsFalse(_db.HasExhibit("test_marker"));
        }

        [UnityTest]
        public IEnumerator TC_LD_06_DeleteExhibit_NonExistent_DoesNotThrow()
        {
            yield return null;
            Assert.DoesNotThrow(() => _db.DeleteExhibit("nonexistent_marker"));
        }

        // ── SaveToPending / HasPending ────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_LD_07_SaveToPending_ThenHasPending_ReturnsTrue()
        {
            _db.SaveToPending("test_marker", MakeSampleExhibit());
            yield return null;
            Assert.IsTrue(_db.HasPending("test_marker"));
        }

        [UnityTest]
        public IEnumerator TC_LD_08_TryGetPending_ReturnsCorrectData()
        {
            var original = MakeSampleExhibit();
            _db.SaveToPending("test_marker", original);
            yield return null;

            bool found = _db.TryGetPending("test_marker", out ExhibitData loaded);

            Assert.IsTrue(found);
            Assert.AreEqual(original.title,     loaded.title);
            Assert.AreEqual(original.updatedAt, loaded.updatedAt);
        }

        // ── MovePendingToExhibits ─────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_LD_09_MovePendingToExhibits_PendingDisappears()
        {
            _db.SaveToPending("test_marker", MakeSampleExhibit());
            yield return null;

            _db.MovePendingToExhibits("test_marker");
            yield return null;

            Assert.IsFalse(_db.HasPending("test_marker"));
        }

        [UnityTest]
        public IEnumerator TC_LD_10_MovePendingToExhibits_ExhibitAppears()
        {
            _db.SaveToPending("test_marker", MakeSampleExhibit());
            yield return null;

            _db.MovePendingToExhibits("test_marker");
            yield return null;

            Assert.IsTrue(_db.HasExhibit("test_marker"));
        }

        [UnityTest]
        public IEnumerator TC_LD_11_MovePendingToExhibits_DataIsPreserved()
        {
            var original = MakeSampleExhibit();
            _db.SaveToPending("test_marker", original);
            yield return null;

            _db.MovePendingToExhibits("test_marker");
            yield return null;

            _db.TryGetExhibit("test_marker", out ExhibitData loaded);
            Assert.AreEqual(original.title,     loaded.title);
            Assert.AreEqual(original.updatedAt, loaded.updatedAt);
        }

        // ── DeletePending ─────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_LD_12_DeletePending_RemovesPendingFile()
        {
            _db.SaveToPending("test_marker", MakeSampleExhibit());
            yield return null;

            _db.DeletePending("test_marker");
            yield return null;

            Assert.IsFalse(_db.HasPending("test_marker"));
        }

        // ── Image Cache ───────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TC_LD_13_SaveImageCache_ThenHasCachedImage_ReturnsTrue()
        {
            byte[] fakeImageData = new byte[] { 0xFF, 0xD8, 0xFF }; // fake JPEG header
            _db.SaveImageCache("test_marker", 0, fakeImageData);
            yield return null;

            Assert.IsTrue(_db.HasCachedImage("test_marker", 0));
        }

        [UnityTest]
        public IEnumerator TC_LD_14_HasCachedImage_WithoutSave_ReturnsFalse()
        {
            yield return null;
            Assert.IsFalse(_db.HasCachedImage("test_marker", 0));
        }

        [UnityTest]
        public IEnumerator TC_LD_15_DeleteExhibit_AlsoDeletesCachedImages()
        {
            _db.SaveExhibit("test_marker", MakeSampleExhibit());
            _db.SaveImageCache("test_marker", 0, new byte[] { 0x01, 0x02 });
            yield return null;

            _db.DeleteExhibit("test_marker");
            yield return null;

            Assert.IsFalse(_db.HasCachedImage("test_marker", 0));
        }
    }
}
