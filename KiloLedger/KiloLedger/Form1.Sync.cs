using KiloLedger.Localization;
using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CarExpenses
{
    public partial class Form1
    {
        private void CreateLocalBackupFromMenu(object sender, EventArgs e)
        {
            try
            {
                int fileCount = DataStore.CountBackupFiles();
                DialogResult confirm = MessageBox.Show(
                    (L10n.Get("confirm.create_pda_backup") + "\r\n") +
                    (L10n.Get("backup.files_to_copy_colon") + " ") + fileCount.ToString(CultureInfo.InvariantCulture) +
                    ("\r\n" + L10n.Get("backup.dat_desc_dot")),
                    L10n.Get("backup.in_memory"),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button1);
                if (confirm != DialogResult.Yes)
                    return;
                string path = DataStore.CreateLocalBackup();
                MessageBox.Show((L10n.Get("msg.local_backup_created") + "\r\n") + path +
                    ("\r\n" + L10n.Get("backup.files_colon") + " ") + fileCount.ToString(CultureInfo.InvariantCulture),
                    L10n.Get("title.backup"));
            }
            catch (Exception ex)
            {
                MessageBox.Show((L10n.Get("error.create_local_backup_failed") + " ") + ex.Message,
                    L10n.Get("title.backup_error"));
            }
        }

        private void RestoreBackupPrompt(bool isLocal)
        {
            string[] backups;
            try
            {
                backups = isLocal ? DataStore.ListLocalBackupNames() : DataStore.ListBackupNames();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    (L10n.Get(isLocal ? "error.read_local_backups_failed" : "error.read_sd_backups_failed") + " ") + ex.Message,
                    L10n.Get("title.restore_error"));
                return;
            }

            if (backups.Length == 0)
            {
                MessageBox.Show(
                    L10n.Get(isLocal ? "error.no_pda_backups" : "error.no_sd_backups"),
                    L10n.Get("title.restore"));
                return;
            }

            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("prompt.choose_backup_date"), backups[0], backups, true)
            };
            string backupName;
            using (EntryEditorForm editor = new EntryEditorForm(
                L10n.Get(isLocal ? "backup.local_copy" : "title.choose_backup"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                backupName = editor.Values[0];
            }

            if (!ConfirmAction(L10n.Get("title.confirm_restore"),
                (L10n.Get(isLocal ? "confirm.replace_with_local_backup" : "confirm.replace_with_sd_backup") + " ") +
                backupName + "?", L10n.Get("button.restore")))
                return;

            try
            {
                if (isLocal)
                    DataStore.RestoreLocalBackup(backupName);
                else
                    DataStore.RestoreBackup(backupName);
                currentCar = DataStore.LoadCarNames()[0];
                ShowHome();
                MessageBox.Show(
                    (L10n.Get(isLocal ? "msg.data_restored_from_local" : "msg.data_restored_from_backup") + " ") +
                    backupName + ".",
                    L10n.Get("title.restore_complete"));
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    (L10n.Get(isLocal ? "error.restore_local_failed" : "error.restore_data_failed") + " ") + ex.Message,
                    L10n.Get("title.restore_error"));
            }
        }

        private void RestoreLocalBackupFromMenu(object sender, EventArgs e)
        {
            RestoreBackupPrompt(true);
        }

        private void RestoreBackupFromMenu(object sender, EventArgs e)
        {
            RestoreBackupPrompt(false);
        }

        private void SyncWithAndroidFromMenu(object sender, EventArgs e)
        {
            string suggestedIp = DataStore.LoadLastSyncAddress();
            if (suggestedIp == null || suggestedIp.Length == 0)
                suggestedIp = "192.168.43.1";
            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("sync.android_ip_hint"), suggestedIp, "text", true),
                new EntryField(L10n.Get("sync.pairing_code_label"), "", "text", true)
            };
            string address;
            string pairingCode;
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("sync.wifi_title"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                address = editor.Values[0].Trim();
                pairingCode = editor.Values[1].Trim();
            }
            DataStore.SaveLastSyncAddress(address);

            if (pairingCode.Length != 6 || !IsDigits(pairingCode))
            {
                MessageBox.Show(L10n.Get("sync.enter_6digit_code"), L10n.Get("title.sync"));
                return;
            }

            bool synced = false;
            Exception lastError = null;
            IntPtr route = IntPtr.Zero;
            Cursor previousCursor = Cursor.Current;
            try
            {
                for (int attempt = 0; attempt < 2 && !synced; attempt++)
                {
                    if (attempt == 1)
                    {
                        Cursor.Current = previousCursor;
                        route = DataStore.OpenRoute(address);
                    }

                    Cursor.Current = Cursors.WaitCursor;
                    using (TcpClient client = new TcpClient())
                    {
                        bool connected = false;
                        try
                        {
                            // Windows Mobile не поддерживает SO_SNDTIMEO/SO_RCVTIMEO.
                            // Установка SendTimeout или ReceiveTimeout бросает SocketException,
                            // а без пакета сообщений .NET CF на экране остаётся только просьба
                            // установить NETCFv35.Messages.
                            ConnectWithin(client, address, 45816, attempt == 0 ? 8000 : 20000);
                            connected = true;
                            try { client.NoDelay = true; }
                            catch (SocketException) { }

                            DataStore.BindSyncSocket(client.Client, 30 * 1000 * 1000);
                            NetworkStream stream = client.GetStream();
                            byte[] handshake = Encoding.UTF8.GetBytes(SyncCrypto.ProtocolHeader +
                                pairingCode + "\n");
                            stream.Write(handshake, 0, handshake.Length);
                            stream.Flush();

                            int status = DataStore.ReadSyncInt32(stream);
                            if (status != 0)
                                throw new IOException(DataStore.ReadSyncMessage(stream));

                            DataStore.BindSyncSocket(client.Client, 5 * 60 * 1000 * 1000);
                            DataStore.WriteSyncSnapshot(stream, pairingCode);
                            status = DataStore.ReadSyncInt32(stream);
                            if (status != 0)
                                throw new IOException(DataStore.ReadSyncMessage(stream));

                            Cursor.Current = Cursors.Default;
                            DataStore.MergeSyncSnapshot(
                                stream,
                                pairingCode,
                                new SyncPlanResolver(ResolveAndroidSyncPlan),
                                new SyncConflictResolver(ResolveAndroidSyncConflict));
                            synced = true;
                        }
                        catch (Exception ex)
                        {
                            lastError = ex;
                            if (attempt == 0 && !connected && ShouldRetryWithRoute(ex))
                                continue;
                            break;
                        }
                        finally
                        {
                            DataStore.BindSyncSocket(null, 0);
                        }
                    }
                }
            }
            finally
            {
                Cursor.Current = previousCursor;
                DataStore.CloseRoute(route);
            }

            if (!synced)
            {
                string detail = ExplainSyncFailure(lastError, address);
                if (detail != null && (detail.IndexOf("отменена") >= 0 || detail.IndexOf(L10n.Get("sync.cancelled_word")) >= 0))
                {
                    MessageBox.Show(L10n.Get("sync.cancelled"), L10n.Get("title.sync"));
                    return;
                }
                MessageBox.Show((L10n.Get("error.sync_failed_colon") + " ") + detail,
                    L10n.Get("title.sync_error"));
                return;
            }

            currentCar = DataStore.LoadCarNames()[0];
            ShowHome();
            SyncJournal journal = SyncMerge.LastJournal;
            if (journal != null)
                MessageBox.Show(journal.FormatSummary(), L10n.Get("title.sync"));
            else
                MessageBox.Show(L10n.Get("msg.sync_complete"), L10n.Get("title.sync"));
        }

        private SyncPlan ResolveAndroidSyncPlan(string summary)
        {
            using (SyncOptionsForm form = new SyncOptionsForm(summary))
            {
                if (form.ShowDialog() != DialogResult.OK)
                {
                    SyncPlan cancelled = new SyncPlan();
                    cancelled.Cancelled = true;
                    return cancelled;
                }
                return form.Plan;
            }
        }

        private SyncConflictChoice ResolveAndroidSyncConflict(
            string title, string localRow, string incomingRow)
        {
            DialogResult result = MessageBox.Show(
                (L10n.Get("sync.on_pda_colon") + "\n") + localRow + ("\n\n" + L10n.Get("sync.on_android_colon") + "\n") + incomingRow +
                ("\n\n" + L10n.Get("sync.yes_android_no_pda")),
                (L10n.Get("sync.conflict_colon") + " ") + title,
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);
            if (result == DialogResult.Yes)
                return SyncConflictChoice.KeepIncoming;
            if (result == DialogResult.No)
                return SyncConflictChoice.KeepLocal;
            return SyncConflictChoice.Cancel;
        }

        private sealed class ConnectAttempt
        {
            internal TcpClient Client;
            internal bool TimedOut;
            internal Exception Error;
            internal readonly object Gate = new object();
            internal ManualResetEvent Finished = new ManualResetEvent(false);
        }

        private static void ConnectWithin(TcpClient client, string host, int port, int timeoutMs)
        {
            ConnectAttempt attempt = new ConnectAttempt();
            attempt.Client = client;
            try
            {
                IPAddress parsed;
                if (!TryParseIpAddress(host, out parsed))
                {
                    client.Connect(host, port);
                    return;
                }

                try
                {
                    // CF: BeginConnect только с EndPoint (не host/IP+port).
                    IPEndPoint endPoint = new IPEndPoint(parsed, port);
                    client.Client.BeginConnect(endPoint,
                        new AsyncCallback(FinishConnect), attempt);
                }
                catch (NotSupportedException)
                {
                    client.Connect(host, port);
                    return;
                }

                if (!attempt.Finished.WaitOne(timeoutMs, false))
                {
                    lock (attempt.Gate)
                    {
                        bool open = false;
                        if (attempt.Error == null)
                        {
                            try
                            {
                                open = client.Client != null && client.Client.Connected;
                            }
                            catch (Exception)
                            {
                                open = false;
                            }
                        }
                        if (open)
                            return;
                        attempt.TimedOut = true;
                        try { client.Close(); }
                        catch (Exception) { }
                    }
                    throw new IOException((L10n.Get("sync.no_response_from") + " ") + host + ":" +
                        port.ToString(CultureInfo.InvariantCulture) +
                        (L10n.Get("sync.android_open_wifi_hint") + " ") +
                        L10n.Get("sync.pda_phone_same_wifi"));
                }
                if (attempt.Error != null)
                    throw attempt.Error;
            }
            finally
            {
                try { attempt.Finished.Close(); }
                catch (Exception) { }
            }
        }

        private static bool TryParseIpAddress(string host, out IPAddress address)
        {
            address = null;
            if (host == null || host.Length == 0)
                return false;
            try
            {
                address = IPAddress.Parse(host);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static void FinishConnect(IAsyncResult result)
        {
            ConnectAttempt attempt = (ConnectAttempt)result.AsyncState;
            lock (attempt.Gate)
            {
                try
                {
                    attempt.Client.Client.EndConnect(result);
                }
                catch (Exception ex)
                {
                    attempt.Error = ex;
                }
                if (attempt.TimedOut || attempt.Error != null)
                {
                    try { attempt.Client.Close(); }
                    catch (Exception) { }
                }
                try { attempt.Finished.Set(); }
                catch (ObjectDisposedException) { }
            }
        }

        private static bool ShouldRetryWithRoute(Exception ex)
        {
            SocketException socket = FindSocketException(ex);
            if (socket != null)
            {
                int code = SocketCode(socket);
                if (code == 10061 || code == 11001 || code == 11004)
                    return false;
                return true;
            }

            IOException io = ex as IOException;
            return io != null && io.Message != null && io.Message.StartsWith(L10n.Get("sync.no_response_from"));
        }

        private static string ExplainSyncFailure(Exception ex, string address)
        {
            if (ex == null)
                return L10n.Get("error.unknown");

            SocketException socket = FindSocketException(ex);
            if (socket != null)
            {
                int code = SocketCode(socket);
                if (code == 10060 || code == 10065 || code == 10051 || code == 10050 || code == 10049)
                    return (L10n.Get("sync.pda_could_not_reach") + " ") + address +
                        (L10n.Get("sync.connect_pda_wifi_hint") + " ") +
                        L10n.Get("sync.and_enter_android_ip");
                if (code == 10061)
                    return (L10n.Get("error.phone_refused_reopen_wifi") + " ") +
                        L10n.Get("sync.keep_window_open");
                if (code == 11001 || code == 11004)
                    return L10n.Get("error.address_open") + address + L10n.Get("error.ip_not_found_enter_android");
                return (L10n.Get("sync.connecting_to") + " ") + address + (" " + L10n.Get("error.failed_code") + " ") +
                    code.ToString(CultureInfo.InvariantCulture) + ".";
            }
            return VisibleExceptionText(ex);
        }

        private static SocketException FindSocketException(Exception ex)
        {
            while (ex != null)
            {
                SocketException socket = ex as SocketException;
                if (socket != null)
                    return socket;
                ex = ex.InnerException;
            }
            return null;
        }

        private static int SocketCode(SocketException socket)
        {
            return socket.ErrorCode != 0 ? socket.ErrorCode : socket.NativeErrorCode;
        }

        private static string VisibleExceptionText(Exception ex)
        {
            string message = ex.Message;
            if (message != null && message.Length > 0 &&
                message.IndexOf("NETCFv35.Messages") < 0)
                return message;

            string text = ex.GetType().Name;
            SocketException socket = ex as SocketException;
            if (socket != null)
                text += (L10n.Get("error.comma_code") + " ") + SocketCode(socket).ToString(CultureInfo.InvariantCulture);
            if (ex.InnerException != null)
                text += " / " + VisibleExceptionText(ex.InnerException);
            return text;
        }

        private static bool IsDigits(string value)
        {
            for (int i = 0; i < value.Length; i++)
                if (value[i] < '0' || value[i] > '9')
                    return false;
            return true;
        }
    }
}
