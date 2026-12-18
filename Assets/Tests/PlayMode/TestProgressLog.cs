using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(EchoLocation.Tests.TestProgressLog))]

namespace EchoLocation.Tests
{
    // Logs each PlayMode test as it starts, so when the editor crashes in
    // CI (no results file) the log's last "[test]" line names the test.
    public class TestProgressLog : ITestRunCallback
    {
        public void RunStarted(ITest testsToRun) { }
        public void RunFinished(ITestResult testResults) { }

        public void TestStarted(ITest test)
        {
            if (!test.IsSuite) Debug.Log($"[test] start {test.FullName}");
        }

        public void TestFinished(ITestResult result)
        {
            if (!result.Test.IsSuite) Debug.Log($"[test] end {result.Test.FullName}: {result.ResultState}");
        }
    }
}
