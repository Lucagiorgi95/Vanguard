using System.IO;
using Game.Core.Data;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.Content
{
    /// <summary>Validates the real JSON files in StreamingAssets/Data: content mistakes fail the test run.</summary>
    public sealed class ShippedDataTests
    {
        [Test]
        public void ShippedData_LoadsAndValidatesWithoutErrors()
        {
            var folder = Path.Combine(Application.streamingAssetsPath, "Data");

            var result = new DataLoader().Load(new DirectoryDataSource(folder));

            Assert.IsTrue(result.Succeeded, result.Report.ToString());
        }
    }
}
