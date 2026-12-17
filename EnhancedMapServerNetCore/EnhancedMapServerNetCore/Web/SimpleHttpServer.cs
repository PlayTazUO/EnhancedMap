using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EnhancedMapServerNetCore.Logging;

namespace EnhancedMapServerNetCore.Web
{
    /// <summary>
    ///     Minimal parsed HTTP request used by the built-in setup/dashboard servers.
    /// </summary>
    public sealed class HttpRequestData
    {
        public string Method { get; set; }
        public string Path { get; set; }
        public Dictionary<string, string> Query { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public byte[] Body { get; set; } = Array.Empty<byte>();
        public IPAddress RemoteAddress { get; set; }

        public string BodyText => Encoding.UTF8.GetString(Body ?? Array.Empty<byte>());

        public string Header(string name)
        {
            Headers.TryGetValue(name, out string value);
            return value;
        }
    }

    public sealed class HttpResponseData
    {
        public int StatusCode { get; set; } = 200;
        public string ContentType { get; set; } = "text/plain; charset=utf-8";
        public byte[] Body { get; set; } = Array.Empty<byte>();
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {["Cache-Control"] = "no-store", ["X-Content-Type-Options"] = "nosniff"};

        /// <summary>Invoked after the response has been written to the socket.</summary>
        public Action AfterSend { get; set; }

        public static HttpResponseData Text(string text, int statusCode = 200, string contentType = "text/plain; charset=utf-8")
        {
            return new HttpResponseData {StatusCode = statusCode, ContentType = contentType, Body = Encoding.UTF8.GetBytes(text ?? string.Empty)};
        }

        public static HttpResponseData Html(string html, int statusCode = 200)
        {
            return Text(html, statusCode, "text/html; charset=utf-8");
        }

        public static HttpResponseData Json(string json, int statusCode = 200)
        {
            return Text(json, statusCode, "application/json; charset=utf-8");
        }

        public static HttpResponseData Json(object value, int statusCode = 200)
        {
            return Json(JsonSerializer.Serialize(value), statusCode);
        }

        public static HttpResponseData Ok()
        {
            return Json(new {ok = true});
        }

        public static HttpResponseData Error(string message, int statusCode = 400)
        {
            return Json(new {ok = false, error = message ?? "Request failed."}, statusCode);
        }
    }

    /// <summary>
    ///     Tiny HTTP/1.1 server built on TcpListener. It intentionally only handles one request
    ///     per connection and closes the socket afterwards, which is all the setup wizard and
    ///     dashboard need while avoiding HttpClient/HttpListener platform URL-ACL issues.
    /// </summary>
    public sealed class SimpleHttpServer : IDisposable
    {
        private const int MaxHeaderBytes = 64 * 1024;
        private const int MaxBodyBytes = 1024 * 1024;
        private const int ReadTimeoutMilliseconds = 15000;

        private readonly Func<HttpRequestData, HttpResponseData> _handler;
        private readonly IPAddress _bindAddress;
        private readonly int _requestedPort;
        private TcpListener _listener;
        private CancellationTokenSource _cancellation;
        private Task _acceptTask;
        private bool _started;

        public SimpleHttpServer(Func<HttpRequestData, HttpResponseData> handler, IPAddress bindAddress = null, int port = 0)
        {
            _handler = handler;
            _bindAddress = bindAddress ?? IPAddress.Any;
            _requestedPort = port;
        }

        public int Port { get; private set; }

        public void Start()
        {
            if (_started)
                return;

            _cancellation = new CancellationTokenSource();
            _listener = new TcpListener(_bindAddress, _requestedPort);
            _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _listener.Start();

            Port = ((IPEndPoint) _listener.LocalEndpoint).Port;
            _started = true;

            _acceptTask = Task.Run(AcceptLoop);
        }

        private async Task AcceptLoop()
        {
            CancellationToken token = _cancellation.Token;

            while (!token.IsCancellationRequested)
            {
                try
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                    _ = Task.Run(() => HandleClient(client), token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    if (token.IsCancellationRequested)
                        break;
                }
                catch (Exception ex)
                {
                    Log.Message(LogTypes.Error, "Web server accept error: " + ex.Message);
                }
            }
        }

        private async Task HandleClient(TcpClient client)
        {
            HttpResponseData response = null;

            try
            {
                using (client)
                {
                    client.NoDelay = true;
                    client.ReceiveTimeout = ReadTimeoutMilliseconds;
                    client.SendTimeout = ReadTimeoutMilliseconds;

                    NetworkStream stream = client.GetStream();
                    HttpRequestData request = await ReadRequest(stream, ((IPEndPoint) client.Client.RemoteEndPoint).Address).ConfigureAwait(false);

                    if (request == null)
                    {
                        response = HttpResponseData.Error("Bad request.", 400);
                    }
                    else
                    {
                        try
                        {
                            response = _handler(request) ?? HttpResponseData.Error("Not found.", 404);
                        }
                        catch (Exception ex)
                        {
                            Log.Message(LogTypes.Error, "Web request error: " + ex.Message);
                            response = HttpResponseData.Error("Internal server error.", 500);
                        }
                    }

                    await WriteResponse(stream, response).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is OperationCanceledException)
            {
                // Browser closed the connection or timed out; nothing useful to log.
            }
            catch (Exception ex)
            {
                Log.Message(LogTypes.Error, "Web connection error: " + ex.Message);
            }
            finally
            {
                try
                {
                    response?.AfterSend?.Invoke();
                }
                catch (Exception ex)
                {
                    Log.Message(LogTypes.Error, "Web response callback error: " + ex.Message);
                }
            }
        }

        private static async Task<HttpRequestData> ReadRequest(NetworkStream stream, IPAddress remote)
        {
            using (CancellationTokenSource timeout = new CancellationTokenSource(ReadTimeoutMilliseconds))
            {
                byte[] buffer = new byte[8192];
                using (MemoryStream headerBuffer = new MemoryStream())
                {
                    int headerEnd = -1;

                    while (headerEnd < 0)
                    {
                        int read = await stream.ReadAsync(buffer, 0, buffer.Length, timeout.Token).ConfigureAwait(false);
                        if (read <= 0)
                            return null;

                        headerBuffer.Write(buffer, 0, read);
                        if (headerBuffer.Length > MaxHeaderBytes)
                            return null;

                        headerEnd = FindHeaderEnd(headerBuffer.GetBuffer(), (int) headerBuffer.Length);
                    }

                    byte[] raw = headerBuffer.ToArray();
                    string headerText = Encoding.ASCII.GetString(raw, 0, headerEnd);
                    string[] lines = headerText.Split(new[] {"\r\n"}, StringSplitOptions.None);
                    if (lines.Length == 0)
                        return null;

                    string[] first = lines[0].Split(' ');
                    if (first.Length < 2)
                        return null;

                    HttpRequestData request = new HttpRequestData
                    {
                        Method = first[0].Trim().ToUpperInvariant(),
                        RemoteAddress = remote
                    };

                    string target = first[1];
                    int question = target.IndexOf('?');
                    string rawPath = question >= 0 ? target.Substring(0, question) : target;
                    string rawQuery = question >= 0 ? target.Substring(question + 1) : string.Empty;

                    request.Path = Uri.UnescapeDataString(rawPath);
                    if (string.IsNullOrEmpty(request.Path))
                        request.Path = "/";

                    if (!string.IsNullOrEmpty(rawQuery))
                    {
                        foreach (string pair in rawQuery.Split('&'))
                        {
                            if (pair.Length == 0)
                                continue;

                            int equals = pair.IndexOf('=');
                            string key = equals >= 0 ? pair.Substring(0, equals) : pair;
                            string value = equals >= 0 ? pair.Substring(equals + 1) : string.Empty;
                            request.Query[WebUtility.UrlDecode(key)] = WebUtility.UrlDecode(value);
                        }
                    }

                    for (int i = 1; i < lines.Length; i++)
                    {
                        int colon = lines[i].IndexOf(':');
                        if (colon <= 0)
                            continue;

                        string name = lines[i].Substring(0, colon).Trim();
                        string value = lines[i].Substring(colon + 1).Trim();
                        request.Headers[name] = value;
                    }

                    int contentLength = 0;
                    string lengthHeader = request.Header("Content-Length");
                    if (!string.IsNullOrEmpty(lengthHeader) && (!int.TryParse(lengthHeader, out contentLength) || contentLength < 0 || contentLength > MaxBodyBytes))
                        return null;

                    int bodyStart = headerEnd + 4; // skip \r\n\r\n
                    int alreadyRead = raw.Length - bodyStart;
                    if (alreadyRead < 0)
                        alreadyRead = 0;

                    byte[] body = new byte[contentLength];
                    int copied = Math.Min(alreadyRead, contentLength);
                    if (copied > 0)
                        Buffer.BlockCopy(raw, bodyStart, body, 0, copied);

                    int offset = copied;
                    while (offset < contentLength)
                    {
                        int read = await stream.ReadAsync(body, offset, contentLength - offset, timeout.Token).ConfigureAwait(false);
                        if (read <= 0)
                            return null;

                        offset += read;
                    }

                    request.Body = body;
                    return request;
                }
            }
        }

        private static int FindHeaderEnd(byte[] buffer, int length)
        {
            for (int i = 0; i <= length - 4; i++)
            {
                if (buffer[i] == '\r' && buffer[i + 1] == '\n' && buffer[i + 2] == '\r' && buffer[i + 3] == '\n')
                    return i;
            }

            return -1;
        }

        private static async Task WriteResponse(NetworkStream stream, HttpResponseData response)
        {
            byte[] body = response.Body ?? Array.Empty<byte>();
            StringBuilder builder = new StringBuilder();
            builder.Append("HTTP/1.1 ").Append(response.StatusCode).Append(' ').Append(GetReason(response.StatusCode)).Append("\r\n");
            builder.Append("Content-Type: ").Append(response.ContentType).Append("\r\n");
            builder.Append("Content-Length: ").Append(body.Length).Append("\r\n");
            builder.Append("Connection: close\r\n");

            foreach (KeyValuePair<string, string> header in response.Headers)
                builder.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");

            builder.Append("\r\n");

            byte[] head = Encoding.ASCII.GetBytes(builder.ToString());
            await stream.WriteAsync(head, 0, head.Length).ConfigureAwait(false);
            if (body.Length > 0)
                await stream.WriteAsync(body, 0, body.Length).ConfigureAwait(false);
            await stream.FlushAsync().ConfigureAwait(false);
        }

        private static string GetReason(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 204: return "No Content";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 409: return "Conflict";
                case 429: return "Too Many Requests";
                default: return "Internal Server Error";
            }
        }

        public void Dispose()
        {
            if (!_started)
                return;

            _started = false;

            try
            {
                _cancellation?.Cancel();
            }
            catch
            {
            }

            try
            {
                _listener?.Stop();
            }
            catch
            {
            }

            _listener = null;
            _cancellation?.Dispose();
            _cancellation = null;
        }
    }
}
