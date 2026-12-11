using NUnit.Framework;

namespace VRRange.Tests
{
    /// <summary>Edit Mode тесты чистой логики оружия (критерии приёмки из ТЗ).</summary>
    public class WeaponLogicTests
    {
        const float Frame = 1f / 72f;

        static WeaponState NewLoaded(FireMode mode, int magRounds = 30)
        {
            var w = new WeaponState(mode);
            w.AttachMagazine(new MagazineState(30, magRounds));
            w.CycleBolt();
            return w;
        }

        /// <summary>Держать спуск N секунд, вернуть число выстрелов и щелчков.</summary>
        static (int shots, int clicks) Hold(TriggerMechanism t, WeaponState w, float seconds)
        {
            int shots = 0, clicks = 0;
            for (float time = 0; time < seconds; time += Frame)
            {
                var r = t.Tick(w, true, Frame);
                shots += r.Shots;
                if (r.DryClick) clicks++;
            }
            return (shots, clicks);
        }

        static void Release(TriggerMechanism t, WeaponState w, float seconds = 0.2f)
        {
            for (float time = 0; time < seconds; time += Frame) t.Tick(w, false, Frame);
        }

        [Test]
        public void Magazine_DefaultsToFull()
        {
            var m = new MagazineState();
            Assert.AreEqual(30, m.Rounds);
            Assert.AreEqual(30, m.Capacity);
        }

        [Test]
        public void NoMagazine_NotCharged_OnlyDryClick()
        {
            var w = new WeaponState(FireMode.Auto);
            var t = new TriggerMechanism(600);
            var (shots, clicks) = Hold(t, w, 1f);
            Assert.AreEqual(0, shots);
            Assert.AreEqual(1, clicks, "Сухой щелчок — ровно один на нажатие");
        }

        [Test]
        public void MagazineAttached_ButNotCharged_DoesNotFire()
        {
            var w = new WeaponState(FireMode.Auto);
            w.AttachMagazine(new MagazineState());
            var t = new TriggerMechanism(600);
            var (shots, clicks) = Hold(t, w, 1f);
            Assert.AreEqual(0, shots);
            Assert.AreEqual(1, clicks);
            Assert.AreEqual(30, w.Magazine.Rounds);
        }

        [Test]
        public void Charging_MovesRoundFromMagazineToChamber()
        {
            var w = new WeaponState(FireMode.Safe);
            w.AttachMagazine(new MagazineState());
            var r = w.CycleBolt();
            Assert.IsTrue(r.Chambered);
            Assert.IsFalse(r.EjectedLiveRound);
            Assert.IsTrue(w.RoundInChamber);
            Assert.AreEqual(29, w.Magazine.Rounds);
            Assert.AreEqual(30, w.TotalRounds);
        }

        [Test]
        public void FullMagazine_Auto_ExactlyThirtyShots_ThenDryClick()
        {
            var w = NewLoaded(FireMode.Auto);
            var t = new TriggerMechanism(600);
            var (shots, clicks) = Hold(t, w, 10f);
            Assert.AreEqual(30, shots);
            Assert.AreEqual(1, clicks, "После опустошения — один сухой щелчок, без автоповтора");
            Assert.IsFalse(w.RoundInChamber);
            Assert.AreEqual(0, w.Magazine.Rounds);
        }

        [Test]
        public void Auto_RespectsRateOfFire()
        {
            var w = NewLoaded(FireMode.Auto);
            var t = new TriggerMechanism(600); // 10 выстрелов/с
            var (shots, _) = Hold(t, w, 1.0f);
            Assert.That(shots, Is.InRange(10, 11));
        }

        [Test]
        public void Auto_RateIsFrameRateIndependent()
        {
            var w = NewLoaded(FireMode.Auto);
            var t = new TriggerMechanism(600);
            int shots = 0;
            for (int i = 0; i < 20; i++) shots += t.Tick(w, true, 0.05f).Shots; // 1 с при 20 FPS
            Assert.That(shots, Is.InRange(10, 11));
        }

        [Test]
        public void ThirtyPlusOne_ReloadWithChamberedRound()
        {
            // Взвели с полным магазином, сменили на полный — 30 в магазине + 1 в патроннике.
            var w = NewLoaded(FireMode.Auto);
            w.DetachMagazine();
            w.AttachMagazine(new MagazineState());
            Assert.AreEqual(31, w.TotalRounds);
            var t = new TriggerMechanism(600);
            var (shots, _) = Hold(t, w, 10f);
            Assert.AreEqual(31, shots);
        }

        [Test]
        public void MagazineDetached_WhileCharged_ExactlyOneShot()
        {
            var w = NewLoaded(FireMode.Auto);
            w.DetachMagazine();
            var t = new TriggerMechanism(600);
            var (shots, clicks) = Hold(t, w, 2f);
            Assert.AreEqual(1, shots);
            Assert.AreEqual(1, clicks);
        }

        [Test]
        public void Recharging_EjectsLiveRound_AndDecrementsMagazine()
        {
            var w = NewLoaded(FireMode.Safe);
            Assert.AreEqual(29, w.Magazine.Rounds);
            var r = w.CycleBolt();
            Assert.IsTrue(r.EjectedLiveRound);
            Assert.IsTrue(r.Chambered);
            Assert.AreEqual(28, w.Magazine.Rounds);
            Assert.AreEqual(29, w.TotalRounds, "Общий счёт уменьшился на 1 (патрон выброшен)");
        }

        [Test]
        public void Recharging_WithoutMagazine_EjectsRound_ChamberEmpty()
        {
            var w = NewLoaded(FireMode.Safe);
            w.DetachMagazine();
            var r = w.CycleBolt();
            Assert.IsTrue(r.EjectedLiveRound);
            Assert.IsFalse(r.Chambered);
            Assert.IsFalse(w.RoundInChamber);
        }

        [Test]
        public void Recharging_EmptyWeapon_NothingEjected()
        {
            var w = new WeaponState();
            var r = w.CycleBolt();
            Assert.IsFalse(r.EjectedLiveRound);
            Assert.IsFalse(r.Chambered);
        }

        [Test]
        public void Safe_DoesNotFire_AndNoClick()
        {
            var w = NewLoaded(FireMode.Safe);
            var t = new TriggerMechanism(600);
            var (shots, clicks) = Hold(t, w, 1f);
            Assert.AreEqual(0, shots);
            Assert.AreEqual(0, clicks);
            Assert.AreEqual(30, w.TotalRounds);
        }

        [Test]
        public void Single_OneShotPerPress()
        {
            var w = NewLoaded(FireMode.Single);
            var t = new TriggerMechanism(600);
            var (shots, _) = Hold(t, w, 2f);
            Assert.AreEqual(1, shots);
            Release(t, w);
            (shots, _) = Hold(t, w, 0.1f);
            Assert.AreEqual(1, shots);
            Assert.AreEqual(28, w.TotalRounds);
        }

        [Test]
        public void Single_ThirtyPresses_ThenDryClickPerPress()
        {
            var w = NewLoaded(FireMode.Single);
            var t = new TriggerMechanism(600);
            int total = 0;
            for (int i = 0; i < 30; i++)
            {
                total += Hold(t, w, 0.05f).shots;
                Release(t, w);
            }
            Assert.AreEqual(30, total);
            var (s, c) = Hold(t, w, 0.5f);
            Assert.AreEqual(0, s);
            Assert.AreEqual(1, c);
            Release(t, w);
            (s, c) = Hold(t, w, 0.5f);
            Assert.AreEqual(1, c, "Новое нажатие — новый щелчок");
        }

        [Test]
        public void NeverFiresMoreThanAvailableRounds()
        {
            for (int rounds = 0; rounds <= 30; rounds += 7)
            {
                var w = NewLoaded(FireMode.Auto, rounds);
                int available = w.TotalRounds;
                var t = new TriggerMechanism(900);
                var (shots, _) = Hold(t, w, 10f);
                Assert.AreEqual(available, shots, $"rounds={rounds}");
            }
        }

        [Test]
        public void ModeCycle_SafeAutoSingle()
        {
            var w = new WeaponState(FireMode.Safe);
            Assert.AreEqual(FireMode.Auto, w.CycleMode());
            Assert.AreEqual(FireMode.Single, w.CycleMode());
            Assert.AreEqual(FireMode.Safe, w.CycleMode());
        }

        [Test]
        public void SwitchToSafe_MidBurst_StopsFire()
        {
            var w = NewLoaded(FireMode.Auto);
            var t = new TriggerMechanism(600);
            Hold(t, w, 0.25f);
            int before = w.TotalRounds;
            w.SetMode(FireMode.Safe);
            var (shots, clicks) = Hold(t, w, 1f);
            Assert.AreEqual(0, shots);
            Assert.AreEqual(0, clicks);
            Assert.AreEqual(before, w.TotalRounds);
        }

        [Test]
        public void AttachSecondMagazine_Rejected()
        {
            var w = new WeaponState();
            Assert.IsTrue(w.AttachMagazine(new MagazineState()));
            Assert.IsFalse(w.AttachMagazine(new MagazineState()));
        }

        [Test]
        public void Reset_ClearsEverything()
        {
            var w = NewLoaded(FireMode.Auto);
            w.Reset();
            Assert.AreEqual(0, w.TotalRounds);
            Assert.IsFalse(w.HasMagazine);
            Assert.AreEqual(FireMode.Safe, w.Mode);
        }
    }
}
