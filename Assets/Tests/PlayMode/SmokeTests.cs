using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EchoLocation.Tests
{
    public class SmokeTests
    {
        [UnityTest]
        public IEnumerator PlayMode_CanRunAtAll()
        {
            yield return null;
            yield return null;
            Assert.Pass();
        }
    }
}
