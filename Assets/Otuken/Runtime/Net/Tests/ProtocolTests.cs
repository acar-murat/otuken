using System;
using System.Collections.Generic;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.Net.Tests
{
    public class QuantTests
    {
        [Test]
        public void AbilityEvent_RoundTrips_AndRejectsABadSlot()
        {
            var w = new ByteWriter(8);
            Messages.WriteAbility(w, new AbilityReport { UnitIndex = 7, Slot = AbilitySlot.Skill2 });
            var r = new ByteReader(w.ToArray());
            var sink = new FakeTarget();
            Messages.ReadEvents(ref r, sink);
            CollectionAssert.AreEqual(new[] { "ability:7:Skill2" }, sink.Log);

            var bad = new ByteWriter(8);
            bad.U8((byte)EventKind.Ability); bad.VarI(1); bad.U8(99);
            Assert.Throws<NetFormatException>(() => { var br = new ByteReader(bad.ToArray()); Messages.ReadEvents(ref br, new FakeTarget()); });
        }

        [Test]
        public void Positions_RoundTripWithinHalfAStep()
        {
            float step = (Quant.PosMaxXZ - Quant.PosMinXZ) / 65535f;
            foreach (var x in new[] { -56f, -12.3456f, 0f, 0.001f, 33.3f, 56f })
                Assert.AreEqual(x, Quant.FromRange16(Quant.Range16(x, Quant.PosMinXZ, Quant.PosMaxXZ), Quant.PosMinXZ, Quant.PosMaxXZ), step * 0.51f);
        }

        [Test]
        public void Positions_ClampOutsideTheRange()
        {
            Assert.AreEqual(Quant.PosMaxXZ, Quant.FromRange16(Quant.Range16(500f, Quant.PosMinXZ, Quant.PosMaxXZ), Quant.PosMinXZ, Quant.PosMaxXZ), 1e-3f);
            Assert.AreEqual(Quant.PosMinXZ, Quant.FromRange16(Quant.Range16(float.NaN, Quant.PosMinXZ, Quant.PosMaxXZ), Quant.PosMinXZ, Quant.PosMaxXZ), 1e-3f);
        }

        [Test]
        public void Angles_WrapAndKeepDirection()
        {
            foreach (var a in new[] { 0f, 1f, -1f, 3.1f, -3.1f, 7f, -20f })
            {
                float d = Quant.FromAngle16(Quant.Angle16(a));
                Assert.AreEqual(MathF.Sin(a), MathF.Sin(d), 1e-3f);
                Assert.AreEqual(MathF.Cos(a), MathF.Cos(d), 1e-3f);
                Assert.That(d, Is.InRange(-MathF.PI, MathF.PI));
            }
        }

        [Test]
        public void Timers_AndVelocities_UseCentiSteps()
        {
            Assert.AreEqual(4.37f, Quant.FromUnsigned16(Quant.Unsigned16(4.37f, Quant.TimerStep), Quant.TimerStep), 0.006f);
            Assert.AreEqual(0f, Quant.FromUnsigned16(Quant.Unsigned16(-2f, Quant.TimerStep), Quant.TimerStep));
            Assert.AreEqual(-13.99f, Quant.FromSigned16(Quant.Signed16(-13.99f, Quant.VelStep), Quant.VelStep), 0.006f);
            Assert.AreEqual(1f, Quant.FromAxis8(Quant.Axis8(3f)), 1e-6f);
        }

        [Test]
        public void ByteBuffer_RoundTripsEveryPrimitive()
        {
            var w = new ByteWriter(4);
            w.U8(7); w.Bool(true); w.U16(65000); w.I16(-12345); w.U32(4000000000u); w.I32(-7); w.F32(1.5f);
            w.VarU(300); w.VarI(-70000); w.Str("Ötüken ışık"); w.Block(new byte[] { 1, 2, 3 }); w.U64(ulong.MaxValue - 5);
            var r = new ByteReader(w.ToArray());
            Assert.AreEqual(7, r.U8()); Assert.IsTrue(r.Bool()); Assert.AreEqual(65000, r.U16()); Assert.AreEqual(-12345, r.I16());
            Assert.AreEqual(4000000000u, r.U32()); Assert.AreEqual(-7, r.I32()); Assert.AreEqual(1.5f, r.F32());
            Assert.AreEqual(300u, r.VarU()); Assert.AreEqual(-70000, r.VarI()); Assert.AreEqual("Ötüken ışık", r.Str());
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, r.Block()); Assert.AreEqual(ulong.MaxValue - 5, r.U64());
            Assert.AreEqual(0, r.Remaining);
            Assert.Throws<NetFormatException>(() => { var rr = new ByteReader(new byte[] { 1 }); rr.U16(); });
        }

        [Test]
        public void Strings_AreCutWithoutSplittingUtf8()
        {
            var w = new ByteWriter();
            w.Str("şşşşş", 5);                 // ş is 2 bytes: only 2 fit
            var r = new ByteReader(w.ToArray());
            Assert.AreEqual("şş", r.Str());
        }
    }

    public class BeaconTests
    {
        [Test]
        public void Beacon_RoundTripsWithEngineTag()
        {
            var b = BeaconData.ForHost("Murat \"the\" host", "orhun", 3, Platform.Pc, true, new[] { "ab12", "cd34" });
            string json = BeaconCodec.Write(b);
            StringAssert.Contains("\"eng\":\"unity\"", json);
            StringAssert.Contains("\"v\":" + NetConst.Protocol, json);
            StringAssert.DoesNotContain("password", json);
            Assert.IsTrue(BeaconCodec.TryParse(json, out var p));
            Assert.AreEqual("otuken", p.Game); Assert.AreEqual(NetConst.Protocol, p.Version); Assert.AreEqual("unity", p.Engine);
            Assert.AreEqual(b.Name, p.Name); Assert.AreEqual("orhun", p.Map); Assert.AreEqual(3, p.Players);
            Assert.IsTrue(p.Locked); CollectionAssert.AreEqual(b.Ids, p.Ids);
            Assert.IsTrue(BeaconCodec.IsCompatible(p, Platform.Pc));
        }

        [Test]
        public void GodotBeacon_WithoutEngineTag_IsListedButIncompatible()
        {
            var browser = new RoomBrowser(Platform.Pc);
            Assert.IsTrue(browser.Observe("192.168.1.10", "{\"game\":\"otuken\",\"v\":5,\"name\":\"Godot room\",\"map\":\"otuken\",\"n\":2,\"pf\":\"pc\",\"lock\":false,\"ids\":[]}", 0f));
            Assert.IsTrue(browser.Observe("192.168.1.11", "{\"game\":\"otuken\",\"v\":100,\"eng\":\"unreal\",\"name\":\"UE\",\"map\":\"olum\",\"n\":1,\"pf\":\"pc\",\"lock\":false,\"ids\":[]}", 0f));
            Assert.IsTrue(browser.Observe("192.168.1.12", BeaconCodec.Write(BeaconData.ForHost("Mine", "otuken", 1, Platform.Pc, false, null)), 0f));
            var rooms = browser.Rooms;
            Assert.AreEqual(3, rooms.Count);
            Assert.IsTrue(rooms[0].Compatible, "joinable rooms sort first");
            Assert.AreEqual("unity", rooms[0].Engine);
            Assert.IsFalse(rooms[1].Compatible); Assert.IsFalse(rooms[2].Compatible);
            CollectionAssert.AreEquivalent(new[] { "godot", "unreal" }, new[] { rooms[1].Engine, rooms[2].Engine });
        }

        [Test]
        public void OtherPlatform_AndOtherGames_AreHidden()
        {
            var browser = new RoomBrowser(Platform.Pc);
            Assert.IsFalse(browser.Observe("10.0.0.2", BeaconCodec.Write(BeaconData.ForHost("Phone", "otuken", 1, Platform.Mobile, false, null)), 0f));
            Assert.IsFalse(browser.Observe("10.0.0.3", "{\"game\":\"other\",\"v\":201}", 0f));
            Assert.IsFalse(browser.Observe("10.0.0.4", "not json at all", 0f));
            Assert.IsFalse(browser.Observe("10.0.0.5", "{\"game\":\"otuken\",\"ids\":[{\"x\":1}]}", 0f));
            Assert.AreEqual(0, browser.Rooms.Count);
        }

        [Test]
        public void Rooms_DropAfter3_5SecondsOfSilence_KeyedBySender()
        {
            var browser = new RoomBrowser(Platform.Pc);
            var b = BeaconData.ForHost("A", "otuken", 1, Platform.Pc, false, new[] { "friend1" });
            browser.Observe("10.0.0.2", b, 0f);
            b.Players = 2;
            browser.Observe("10.0.0.2", b, 1f);           // same sender: same room, updated
            Assert.AreEqual(1, browser.Rooms.Count);
            Assert.AreEqual(2, browser.Rooms[0].Players);
            Assert.AreEqual("10.0.0.2", browser.RoomOf("friend1"));
            browser.Prune(4.4f);
            Assert.AreEqual(1, browser.Rooms.Count, "3.4 s of silence keeps the room");
            browser.Prune(4.6f);
            Assert.AreEqual(0, browser.Rooms.Count);
        }

        [Test]
        public void MiniJson_HandlesEscapesAndRejectsNesting()
        {
            var d = new Dictionary<string, object>();
            Assert.IsTrue(MiniJson.TryParseObject("{ \"a\" : \"x\\\"y\\u0041\", \"b\": -1.5e2, \"c\": null, \"d\": [true, \"s\"] }", d));
            Assert.AreEqual("x\"yA", d["a"]); Assert.AreEqual(-150.0, d["b"]); Assert.IsNull(d["c"]);
            Assert.AreEqual(2, ((List<object>)d["d"]).Count);
            Assert.IsFalse(MiniJson.TryParseObject("{\"a\":{\"b\":1}}", d));
            Assert.IsFalse(MiniJson.TryParseObject("{\"a\":1", d));
        }
    }
}
