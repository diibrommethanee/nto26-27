using System.IO;
using _Project.Develop.Data;
using _Project.Develop.Gameplay.Quests;
using _Project.Develop.Infrastructure.EntryPoints;
using NUnit.Framework;

namespace _Project.Tests
{
    public class CheckpointServiceTests
    {
        private sealed class LegacyParticipant : ISavable { }

        [Test]
        public void RestoreAcceptsVersionOneCheckpoint()
        {
            var path = CheckpointService.SavePath;
            var hadSave = File.Exists(path);
            var previousSave = hadSave ? File.ReadAllBytes(path) : null;

            try
            {
                var json = $"{{\"version\":1,\"records\":{{\"{typeof(LegacyParticipant).FullName}\":{{}}}}}}";
                File.WriteAllText(path, json);

                var service = new CheckpointService(
                    new ISavable[] { new LegacyParticipant() },
                    new Progression(_ => { }, System.Array.Empty<CarriageRegion>()));

                Assert.DoesNotThrow(service.Restore);
            }
            finally
            {
                if (hadSave) File.WriteAllBytes(path, previousSave);
                else if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
