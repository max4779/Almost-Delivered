using AlmostDelivered.Gameplay.Payload;
using AlmostDelivered.Gameplay.Support;
using NUnit.Framework;

namespace AlmostDelivered.Tests.EditMode
{
    public sealed class MissionRewardPolicyTests
    {
        [Test]
        public void DeliverySettlesAtMostTwoObjectivesOnceAtTheEnd()
        {
            var reward = MissionRewardPolicy.Calculate(PayloadMissionPhase.Completed, 3, 1f);
            Assert.That(reward.Delivery, Is.EqualTo(20));
            Assert.That(reward.Objectives, Is.EqualTo(12));
            Assert.That(reward.Total, Is.EqualTo(32));
        }

        [Test]
        public void EarlyCargoLossCannotFarmEvacuationCredits()
        {
            Assert.That(MissionRewardPolicy.Calculate(PayloadMissionPhase.Escaped, 2, .49f).Total,
                Is.Zero);
            Assert.That(MissionRewardPolicy.Calculate(PayloadMissionPhase.Escaped, 2, .5f).Total,
                Is.EqualTo(4));
            Assert.That(MissionRewardPolicy.Calculate(PayloadMissionPhase.Failed, 2, 1f).Total,
                Is.Zero);
        }
    }
}
