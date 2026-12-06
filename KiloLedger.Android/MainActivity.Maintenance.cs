using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Widget;
using KiloLedger.Localization;

namespace KiloLedger.Android;

public sealed partial class MainActivity
{
    private void ShowDataIntegrity()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.load_or_create_first"));
            return;
        }
        DataIntegrity.Report report;
        try
        {
            report = DataIntegrity.Check(DataDirectory);
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.integrity_check_failed") + " ") + ex.Message);
            return;
        }
        string text = DataIntegrity.Format(report);
        AlertDialog.Builder builder = new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.data_integrity"))
            .SetMessage(text)
            .SetNegativeButton(L10n.Get("button.close"), delegate { });
        if (report.CanSimpleFix)
        {
            builder.SetPositiveButton(L10n.Get("button.fix_simple"), (sender, args) =>
            {
                try
                {
                    int n = DataIntegrity.ApplySimpleFixes(DataDirectory, report);
                    ShowMessage(n > 0
                        ? (L10n.Get("msg.categories_added") + " ") + n + "."
                        : L10n.Get("integrity.nothing_to_fix"));
                }
                catch (Exception ex)
                {
                    ShowMessage((L10n.Get("error.fix_failed") + " ") + ex.Message);
                }
            });
        }
        builder.Show();
    }

    private void ShowDuplicates()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.load_or_create_first"));
            return;
        }
        List<DuplicateFinder.Group> groups;
        try
        {
            groups = DuplicateFinder.FindAll(DataDirectory);
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.find_duplicates_failed") + " ") + ex.Message);
            return;
        }
        if (groups.Count == 0)
        {
            ShowMessage(L10n.Get("msg.no_duplicates"));
            return;
        }

        List<string> labels = new List<string>();
        for (int g = 0; g < groups.Count; g++)
        {
            DuplicateFinder.Group group = groups[g];
            labels.Add(group.Title + " · " + group.Reason + " ×" + group.Indexes.Count);
        }

        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.duplicates"))
            .SetItems(labels.ToArray(), (sender, args) =>
            {
                if (args.Which < 0 || args.Which >= groups.Count)
                    return;
                ShowDuplicateGroup(groups[args.Which]);
            })
            .SetNegativeButton(L10n.Get("button.close"), delegate { })
            .Show();
    }

    private void ShowDuplicateGroup(DuplicateFinder.Group group)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(group.Title).Append(" · ").Append(group.Reason).Append('\n');
        for (int i = 0; i < group.Rows.Count; i++)
        {
            sb.Append(i == 0 ? "\n✓ оставить: " : "\n· лишняя: ");
            sb.Append(DuplicateFinder.FormatRow(group.Rows[i]));
        }
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("title.duplicate_group"))
            .SetMessage(sb.ToString())
            .SetPositiveButton(L10n.Get("button.delete_extra"), (sender, args) =>
            {
                try
                {
                    List<int> toDelete = new List<int>();
                    for (int i = 1; i < group.Indexes.Count; i++)
                        toDelete.Add(group.Indexes[i]);
                    toDelete.Sort();
                    for (int i = toDelete.Count - 1; i >= 0; i--)
                        ExpenseDataStore.DeleteRecord(DataDirectory, group.FileName, toDelete[i]);
                    RefreshRecords();
                    ShowMessage(L10n.Get("msg.extra_records_deleted_keep_first"));
                }
                catch (Exception ex)
                {
                    ShowMessage((L10n.Get("error.delete_failed") + " ") + ex.Message);
                }
            })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void ConfigureGoogleSync()
    {
        string scriptUrl;
        string token;
        GoogleSyncService.LoadSettings(this, out scriptUrl, out token);
        EditText urlInput = new EditText(this) { Hint = "URL Apps Script", Text = scriptUrl };
        EditText tokenInput = new EditText(this) { Hint = "SYNC_TOKEN", Text = token };
        LinearLayout box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(20), Dp(8), Dp(20), Dp(8));
        TextView help = new TextView(this);
        help.Text = (L10n.Get("wizard.gs_summary") + " ") +
            L10n.Get("hint.desktop_wizard_readme");
        help.TextSize = 13;
        help.SetPadding(0, 0, 0, Dp(8));
        box.AddView(help);
        box.AddView(urlInput);
        box.AddView(tokenInput);
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.google_settings"))
            .SetView(box)
            .SetPositiveButton(L10n.Get("button.save"), delegate
            {
                GoogleSyncService.SaveSettings(this, urlInput.Text, tokenInput.Text);
                ShowMessage(L10n.Get("msg.google_settings_saved"));
            })
            .SetNeutralButton(L10n.Get("menu.help"), delegate { ShowGoogleSyncHelp(); })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void ShowGoogleSyncHelp()
    {
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("title.google_sync_help"))
            .SetMessage(
                (L10n.Get("wizard.gs_step1_open") + "\n") +
                (L10n.Get("wizard.gs_step2_code") + "\n") +
                (L10n.Get("wizard.gs_step3_token") + "\n") +
                (L10n.Get("wizard.gs_step4_deploy") + "\n\n") +
                (L10n.Get("hint.desktop_google_wizard_btn") + "\n") +
                L10n.Get("hint.github_google_sync_readme"))
            .SetPositiveButton("OK", delegate { })
            .Show();
    }

    private void SyncGoogle()
    {
        if (syncActive)
        {
            ShowMessage(L10n.Get("error.stop_wifi_sync_first"));
            return;
        }
        string scriptUrl;
        string token;
        GoogleSyncService.LoadSettings(this, out scriptUrl, out token);
        if (String.IsNullOrWhiteSpace(scriptUrl) || String.IsNullOrWhiteSpace(token))
        {
            new AlertDialog.Builder(this)
                .SetTitle(L10n.Get("button.google_sync"))
                .SetMessage(L10n.Get("error.specify_url_and_token_first"))
                .SetPositiveButton(L10n.Get("button.google_settings"), delegate { ConfigureGoogleSync(); })
                .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
                .Show();
            return;
        }
        status.Text = L10n.Get("status.google_syncing");
        Task.Run(async delegate
        {
            try
            {
                string message = await GoogleSyncService.SyncAsync(
                    this,
                    DataDirectory,
                    delegate(string summary) { return ResolveSyncPlan(summary, "Google", false); },
                    delegate(string title, string localRow, string incomingRow)
                    {
                        return ResolveSyncConflict(title, localRow, incomingRow, "Google", false);
                    }).ConfigureAwait(false);
                RunOnUiThread(delegate
                {
                    if (IsFinishing) return;
                    RefreshRecords();
                    ShowMessage(message);
                });
            }
            catch (GoogleSyncService.EmptyRemoteGoogleException)
            {
                RunOnUiThread(delegate
                {
                    if (IsFinishing) return;
                    RefreshRecords();
                    new AlertDialog.Builder(this)
                        .SetTitle(L10n.Get("button.google_sync"))
                        .SetMessage(L10n.Get("msg.google_sheet_empty_add_car"))
                        .SetPositiveButton(L10n.Get("button.add_car"), delegate { StartFromScratch(); })
                        .SetNegativeButton(L10n.Get("button.close"), delegate { })
                        .Show();
                });
            }
            catch (OperationCanceledException)
            {
                RunOnUiThread(delegate
                {
                    if (IsFinishing) return;
                    RefreshRecords();
                    ShowMessage(L10n.Get("msg.google_sync_cancelled"));
                });
            }
            catch (Exception ex)
            {
                RunOnUiThread(delegate
                {
                    if (IsFinishing) return;
                    RefreshRecords();
                    ShowMessage("Google sync: " + ex.Message);
                });
            }
        });
    }

    private SyncConflictChoice ResolveSyncConflict(
        string title, string localRow, string incomingRow, string remoteName, bool requireSyncActive)
    {
        SyncConflictChoice choice = SyncConflictChoice.Cancel;
        using (ManualResetEventSlim completed = new ManualResetEventSlim(false))
        {
            try
            {
                RunOnUiThread(delegate
                {
                    if (IsFinishing)
                    {
                        completed.Set();
                        return;
                    }
                    new AlertDialog.Builder(this)
                        .SetTitle((L10n.Get("sync.conflict_colon") + " ") + title)
                        .SetMessage((L10n.Get("sync.on_android_colon") + "\n") + localRow + ("\n\n" + L10n.Get("common.on_preposition") + " ") + remoteName + ":\n" +
                            incomingRow + ("\n\n" + L10n.Get("sync.which_record_to_keep")))
                        .SetCancelable(false)
                        .SetNegativeButton(L10n.Get("sync.keep_android"), delegate
                        {
                            choice = SyncConflictChoice.KeepLocal;
                            completed.Set();
                        })
                        .SetPositiveButton((L10n.Get("button.keep") + " ") + remoteName, delegate
                        {
                            choice = SyncConflictChoice.KeepIncoming;
                            completed.Set();
                        })
                        .SetNeutralButton(L10n.Get("button.cancel_sync"), delegate
                        {
                            choice = SyncConflictChoice.Cancel;
                            completed.Set();
                        })
                        .Show();
                });
            }
            catch
            {
                completed.Set();
                throw;
            }
            while (!completed.Wait(1000))
            {
                if (requireSyncActive && !syncActive)
                    return SyncConflictChoice.Cancel;
            }
        }
        return choice;
    }

    private void StopWiFiSync()
    {
        TcpListener listener = syncListener;
        TcpClient client = syncClient;
        syncListener = null;
        syncClient = null;
        syncActive = false;
        if (listener != null)
            listener.Stop();
        if (client != null)
            client.Close();
        UpdateSyncButtonState();
    }

    private void CreateLocalBackup()
    {
        try
        {
            string name = ExpenseDataStore.CreateBackup(DataDirectory);
            ShowMessage((L10n.Get("msg.backup_created_in_app") + " ") + name +
                ("\n" + L10n.Get("backup.phone_loss_tip")));
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.create_backup_failed") + " ") + ex.Message);
        }
    }

    private void RestoreLocalBackup()
    {
        try
        {
            List<string> backups = ExpenseDataStore.ListBackupNames(DataDirectory);
            if (backups.Count == 0)
            {
                ShowMessage(L10n.Get("error.no_phone_backups"));
                return;
            }
            string[] names = backups.ToArray();
            new AlertDialog.Builder(this)
                .SetTitle(L10n.Get("prompt.select_backup"))
                .SetItems(names, delegate(object sender, DialogClickEventArgs e)
                {
                    ConfirmRestore(names[e.Which]);
                })
                .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
                .Show();
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.read_backups_failed") + " ") + ex.Message);
        }
    }

    private void ConfirmRestore(string name)
    {
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("confirm.restore_backup"))
            .SetMessage((L10n.Get("confirm.replace_with_backup_inline") + " ") + name + "?")
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .SetPositiveButton(L10n.Get("button.restore"), delegate
            {
                try
                {
                    ExpenseDataStore.RestoreBackup(DataDirectory, name);
                    List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
                    if (cars.IndexOf(currentCar) < 0)
                        SetCurrentCar(cars[0]);
                    RefreshRecords();
                    ShowMessage(L10n.Get("msg.data_restored"));
                }
                catch (Exception ex)
                {
                    ShowMessage((L10n.Get("error.restore_backup_failed") + " ") + ex.Message);
                }
            })
            .Show();
    }
}
