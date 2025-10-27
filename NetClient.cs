// ==========================================
// File: NetClient.cs
// ==========================================
using Newtonsoft.Json;
using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BubbleBobble
{
    /// <summary>
    /// 서버와의 TCP 연결/수신 루프를 관리
    /// - JSON 1줄(line) 단위로 송수신
    /// </summary>
    public class NetClient : IDisposable
    {
        TcpClient _tcp;
        StreamReader _reader;
        StreamWriter _writer;
        CancellationTokenSource _cts;
        Task _recv; // 수신 루프 태스크

        /// <summary>현재 소켓 연결 여부</summary>
        public bool IsConnected { get { return _tcp != null && _tcp.Connected; } }

        /// <summary>서버가 부여한 세션/클라이언트 ID (welcome 수신 시 갱신)</summary>
        public int MyId { get; private set; }

        /// <summary>서버로부터 수신된 메시지 이벤트(파싱 성공 시 호출)</summary>
        public event Action<dynamic> OnMessage;

        /// <summary>
        /// 서버 접속 및 수신 루프 시작
        /// </summary>
        public async Task ConnectAsync(string host, int port)
        {
            _tcp = new TcpClient();
            await _tcp.ConnectAsync(host, port);
            _tcp.NoDelay = true; // Nagle 비활성화 → 작은 패킷 지연 감소

            var ns = _tcp.GetStream();
            _reader = new StreamReader(ns, Encoding.UTF8);
            _writer = new StreamWriter(ns, new UTF8Encoding(false)) { AutoFlush = true };

            _cts = new CancellationTokenSource();
            _recv = Task.Run(delegate { return RecvLoop(_cts.Token); });
        }

        /// <summary>
        /// 수신 루프: JSON 한 줄씩 읽어 역직렬화 후 이벤트로 전달
        /// </summary>
        async Task RecvLoop(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var line = await _reader.ReadLineAsync();
                    if (line == null) break; // 서버 종료/연결 끊김

                    dynamic msg = null;
                    try { msg = JsonConvert.DeserializeObject(line); }
                    catch { continue; } // 파싱 실패는 무시

                    if (msg != null && msg.type != null && (string)msg.type == "welcome")
                        MyId = msg.id != null ? (int)msg.id : 0;

                    var handler = OnMessage;
                    if (handler != null) handler(msg);
                }
            }
            catch
            {
                // 네트워크 예외는 호출 측 UI에서 상태로 처리 가능
            }
        }

        /// <summary>
        /// JSON 객체를 1줄 문자열로 직렬화하여 전송
        /// </summary>
        public Task SendAsync(object o)
        {
            if (!IsConnected) return Task.CompletedTask;
            try { return _writer.WriteAsync(JsonConvert.SerializeObject(o) + "\n"); }
            catch { return Task.CompletedTask; }
        }

        /// <summary>
        /// 연결 및 리소스 정리(소유 스트림만 닫음)
        /// </summary>
        public void Dispose()
        {
            try { if (_cts != null) _cts.Cancel(); } catch { }
            try { if (_tcp != null) _tcp.Close(); } catch { }
            try { if (_reader != null) _reader.Dispose(); } catch { }
            try { if (_writer != null) _writer.Dispose(); } catch { }
        }
    }
}
