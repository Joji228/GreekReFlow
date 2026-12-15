using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// Test helper for the end-to-end test: a WebView2 window with one typing box, as in new Teams. Its title shows
// "WebBox: ", how many characters Backspace erased since the box was last emptied (Ctrl+A, Delete), "|", and what the box holds, so the
// test can read both. An erase count above zero where nothing needed fixing means a word was retyped for nothing.
//   WebBox plain  a plain text box
//   WebBox slow   a rich text box (contenteditable) that does slow work on every key, like a busy chat app
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        bool slow = args.Length > 0 && args[0] == "slow";
        ApplicationConfiguration.Initialize();
        Form form = new Form { Text = "WebBox: 0|", Width = 900, Height = 500, StartPosition = FormStartPosition.CenterScreen };
        WebView2 web = new WebView2 { Dock = DockStyle.Fill };
        form.Controls.Add(web);
        string box = slow
            ? "<div id=b contenteditable style='width:95vw;height:85vh;font-size:24px;outline:1px solid #888'></div>"
            : "<textarea id=b style='width:95vw;height:85vh;font-size:24px'></textarea>";
        string busy = slow ? "const t = performance.now(); while (performance.now() - t < 25) {}" : "";
        string page = "<!DOCTYPE html><meta charset=utf-8><body style='margin:8px'>" + box + "<script>" +
            "const b = document.getElementById('b');" +
            "const text = () => b.value !== undefined ? b.value : b.innerText.replace(/\u00a0/g, ' ');" +
            "let erased = 0;" +
            "b.addEventListener('keydown', () => { " + busy + " });" +
            "b.addEventListener('input', e => {" +
            "  if (e.inputType === 'deleteContentBackward') erased++; else if (e.inputType === 'deleteContentForward') erased = 0;" +
            "  chrome.webview.postMessage(erased + '|' + text()); });" +
            "b.focus();</script>";
        form.Shown += async (_, _) =>
        {
            CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Path.GetTempPath(), "webbox-" + (slow ? "slow" : "plain")));
            await web.EnsureCoreWebView2Async(env);
            web.CoreWebView2.WebMessageReceived += (_, e) => form.Text = "WebBox: " + e.TryGetWebMessageAsString();
            web.NavigateToString(page);
            web.Focus();
        };
        form.Activated += (_, _) => web.Focus();
        Application.Run(form);
    }
}
