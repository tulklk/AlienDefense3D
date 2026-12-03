using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace AlienDefense.EditorTools.Testing
{
    /// <summary>Writes a one-file summary of every finished Test Runner run (EditMode or PlayMode) to
    /// Logs/TestRuns/last_&lt;mode&gt;.txt: pass / fail / skip counts and each failure. Registered on every domain load, so
    /// it also survives the domain reload a PlayMode run performs (callbacks registered from a one-off script do not).</summary>
    [InitializeOnLoad]
    internal static class TestRunResultsLogger
    {
        static TestRunResultsLogger()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Callbacks());
        }

        private sealed class Callbacks : ICallbacks
        {
            private string _mode = "run";

            public void RunStarted(ITestAdaptor testsToRun)
            {
                _mode = testsToRun != null && testsToRun.TestMode == TestMode.PlayMode ? "playmode" : "editmode";
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                var sb = new StringBuilder();
                sb.Append("finished ").Append(System.DateTime.UtcNow.ToString("u")).Append(" pass=").Append(result.PassCount)
                    .Append(" fail=").Append(result.FailCount).Append(" skip=").Append(result.SkipCount).Append('\n');
                Collect(result, sb);
                Directory.CreateDirectory("Logs/TestRuns");
                File.WriteAllText("Logs/TestRuns/last_" + _mode + ".txt", sb.ToString());
            }

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
            }

            private static void Collect(ITestResultAdaptor r, StringBuilder sb)
            {
                if (!r.HasChildren && r.TestStatus == TestStatus.Failed)
                {
                    string message = r.Message ?? string.Empty;
                    int nl = message.IndexOf('\n');
                    sb.Append("FAIL ").Append(r.FullName).Append(" :: ").Append(nl >= 0 ? message.Substring(0, nl) : message).Append('\n');
                }

                if (r.HasChildren)
                {
                    foreach (ITestResultAdaptor child in r.Children) Collect(child, sb);
                }
            }
        }
    }
}
