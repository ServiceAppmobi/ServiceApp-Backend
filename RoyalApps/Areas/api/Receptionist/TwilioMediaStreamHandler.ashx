<%@ WebHandler Language="C#" Class="RoyalApps.Areas.api.Receptionist.TwilioMediaStreamHandler" %>
using System;
using System.Web;
using System.Web.WebSockets;

namespace RoyalApps.Areas.api.Receptionist
{
    /// <summary>
    /// IIS WebSocket endpoint for Twilio Media Streams:
    /// wss://{host}/Areas/api/Receptionist/TwilioMediaStreamHandler.ashx
    /// </summary>
    public class TwilioMediaStreamHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext context)
        {
            if (context.IsWebSocketRequest)
            {
                context.AcceptWebSocketRequest(async wsContext =>
                {
                    var bridge = new GeminiTwilioBridge(wsContext.WebSocket);
                    await bridge.RunAsync().ConfigureAwait(false);
                });
            }
            else
            {
                context.Response.StatusCode = 400;
                context.Response.ContentType = "text/plain";
                context.Response.Write("WebSocket connection required for Twilio Media Streams.");
            }
        }
    }
}
