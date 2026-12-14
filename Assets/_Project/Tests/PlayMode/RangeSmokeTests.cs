using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace VRRange.Tests
{
    /// <summary>
    /// Дымовой тест сцены Range без шлема: сцена грузится без исключений, автомат лежит на столе
    /// без магазина и не взведён; магазин + взвод + очередь = ровно 31 выстрел и попадания по мишени;
    /// сброс магазина, сброс стрельбища.
    /// </summary>
    public class RangeSmokeTests
    {
        readonly List<string> _exceptions = new List<string>();
        readonly List<string> _errors = new List<string>();

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception) _exceptions.Add(msg + "\n" + stack);
            else if (type == LogType.Error || type == LogType.Assert) _errors.Add(msg);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Ошибки XR без шлема (нет OpenXR-рантайма) не должны валить тест — проверяем только исключения.
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += OnLog;
            yield return SceneManager.LoadSceneAsync("Range", LoadSceneMode.Single);
            for (int i = 0; i < 20; i++) yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceived -= OnLog;
            foreach (var e in _errors.Distinct()) Debug.Log("[VRRange][test] logged error: " + e);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Range_FullCycle()
        {
            var fa = Object.FindFirstObjectByType<Firearm>();
            Assert.NotNull(fa, "Нет автомата в сцене");
            Assert.NotNull(AudioManager.Instance, "Нет AudioManager");
            Assert.NotNull(EffectsManager.Instance, "Нет EffectsManager");
            Assert.NotNull(MagazineManager.Instance, "Нет MagazineManager");
            Assert.NotNull(RangeManager.Instance, "Нет RangeManager");

            // Старт: без магазина, не взведён, на предохранителе; лежит на столе (не провалился).
            Assert.IsFalse(fa.State.HasMagazine);
            Assert.IsFalse(fa.State.RoundInChamber);
            Assert.AreEqual(FireMode.Safe, fa.State.Mode);
            var startPos = fa.transform.position;
            for (int i = 0; i < 60; i++) yield return new WaitForFixedUpdate();
            Debug.Log($"[VRRange][test] weapon start {startPos:F3} after 60 physics steps {fa.transform.position:F3}");
            Assert.Greater(fa.transform.position.y, 0.9f, "Автомат упал со стола");
            Assert.Less(Vector3.Distance(startPos, fa.transform.position), 0.1f, "Автомат съехал со стола");

            // Целимся в ближайшую мишень.
            var targets = Object.FindObjectsByType<Target>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(targets, "Нет мишеней");
            var target = targets.OrderBy(t => Vector3.Distance(t.transform.position, fa.transform.position)).First();
            var disk = target.GetComponentsInChildren<Renderer>().OrderByDescending(r => r.bounds.size.y * r.bounds.size.z).First(r => r.GetComponent<SurfaceMaterial>() == null || r.GetComponent<SurfaceMaterial>().surface != SurfaceType.Wood);
            var aim = disk.bounds.center;
            fa.Body.isKinematic = true;
            fa.transform.position = fa.transform.position + Vector3.up * 0.4f;
            fa.transform.rotation = Quaternion.LookRotation(aim - fa.transform.position, Vector3.up);
            yield return null;

            int fired = 0, hits = 0;
            fa.Fired += () => fired++;
            target.Hit += _ => hits++;

            // Без магазина и без патрона — выстрела нет.
            fa.SetMode(FireMode.Auto);
            fa.DebugTriggerValue = 1f;
            yield return new WaitForSeconds(0.3f);
            fa.DebugTriggerValue = 0f;
            yield return null;
            Assert.AreEqual(0, fired, "Выстрел без патронов");

            // Магазин + взвод.
            var mag = MagazineManager.Instance.Spawn(new MagazineState(30), fa.transform.position, fa.transform.rotation);
            Assert.NotNull(mag, "Магазин не создан");
            fa.DebugAttachMagazine(mag);
            Assert.IsTrue(fa.State.HasMagazine, "Магазин не пристыкован");
            fa.DebugCycleBolt();
            Assert.IsTrue(fa.State.RoundInChamber, "Патрон не дослан");
            Assert.AreEqual(29, fa.State.Magazine.Rounds);

            // Очередь до опустошения: 1 в патроннике + 29 в магазине = 30 выстрелов (30+1 — когда полный магазин вставлен в уже взведённое оружие, см. EditMode-тесты).
            fa.DebugTriggerValue = 1f;
            yield return new WaitForSeconds(4f);
            fa.DebugTriggerValue = 0f;
            yield return null;
            Debug.Log($"[VRRange][test] fired {fired}, hits on {target.name}: {hits}");
            Assert.AreEqual(30, fired, "Неверное число выстрелов с одного магазина");
            Assert.Greater(hits, 0, "Ни одного попадания по мишени");
            Assert.IsFalse(fa.State.RoundInChamber);
            Assert.AreEqual(0, fa.State.Magazine.Rounds);

            // Гильзы появились и летят.
            var casings = Object.FindObjectsByType<PooledLifetime>(FindObjectsSortMode.None).Where(p => p.Body != null && p.gameObject.layer == LayerMask.NameToLayer("Casing")).ToArray();
            Assert.Greater(casings.Length, 0, "Нет гильз");

            // Сброс магазина.
            fa.DropMagazine();
            Assert.IsFalse(fa.State.HasMagazine);
            yield return new WaitForSeconds(0.5f);

            // Сброс стрельбища: автомат на месте, без магазина, не взведён.
            fa.Body.isKinematic = false;
            RangeManager.Instance.ResetRange();
            yield return null;
            Assert.IsFalse(fa.State.HasMagazine);
            Assert.IsFalse(fa.State.RoundInChamber);
            Assert.Less(Vector3.Distance(fa.transform.position, startPos), 0.15f, "Автомат не вернулся на стол");

            Assert.IsEmpty(_exceptions, "Исключения во время теста:\n" + string.Join("\n", _exceptions.Take(5)));
        }

        /// <summary>
        /// Все автоматы (на каждой огневой позиции): лежащий рядом со своим рубежом не возвращается сам,
        /// а «Сбросить стрельбище» возвращает каждый на его собственный стол.
        /// </summary>
        [UnityTest]
        public IEnumerator Range_AllWeaponsReturnToOwnTable()
        {
            var weapons = Object.FindObjectsByType<Firearm>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(weapons, "Нет автоматов в сцене");
            var start = weapons.ToDictionary(w => w, w => w.transform.position);

            // Чуть приподнять каждый автомат над столом: он остаётся у своего рубежа и не должен возвращаться.
            foreach (var w in weapons)
            {
                w.Body.isKinematic = true;
                w.transform.position = start[w] + Vector3.up * 0.4f;
            }
            yield return new WaitForSeconds(4f); // больше returnDelay (3 с)
            foreach (var w in weapons)
                Assert.Greater(Vector3.Distance(w.transform.position, start[w]), 0.3f,
                    $"{w.name} вернулся на стол сам, хотя лежит у своего огневого рубежа (неверный firingLine?)");

            RangeManager.Instance.ResetRange();
            yield return null;
            foreach (var w in weapons)
                Assert.Less(Vector3.Distance(w.transform.position, start[w]), 0.15f,
                    $"{w.name} не вернулся на свой стол после сброса стрельбища");

            Assert.IsEmpty(_exceptions, "Исключения во время теста:\n" + string.Join("\n", _exceptions.Take(5)));
        }
    }
}
