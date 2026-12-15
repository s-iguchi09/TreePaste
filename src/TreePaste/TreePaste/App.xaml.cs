using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using TreePaste.Properties;
using TreePaste.Services;
using TreePaste.Views;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace TreePaste
{
    /// <summary>
    /// アプリケーションのエントリポイントとなる App クラス。起動時の初期化処理を担当する。
    /// App class that serves as the application entry point. Handles initialization on startup.
    /// </summary>
    public partial class App : Application
    {
        private MainWindow? _mainWindow;
        private Mutex? _mutex;

        /// <summary>
        /// アプリケーション起動時にメインウィンドウの生成とウォームアップ処理を行う。
        /// Creates the main window and performs warm-up processing on application startup.
        /// </summary>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            RegisterUnhandledExceptionHandlers();

            _mutex = new Mutex(true, "TreePaste_SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                _mutex.Dispose();
                Shutdown();
                return;
            }

            _mainWindow = new MainWindow();

            // ウィンドウハンドルを事前生成しておくことで、
            // 初回表示時に一瞬チラつく問題を回避する
            var helper = new WindowInteropHelper(_mainWindow);
            helper.EnsureHandle();

            // COM (Shell.Application) と Windows Forms アセンブリを
            // バックグラウンドで事前初期化し、初回ホットキー時の遅延を削減する
            Task.Run(ExplorerHelper.PreWarm);
        }

        /// <summary>
        /// 未処理の例外を受け止める 3 つの経路を登録する。
        /// Registers handlers for the three routes of unhandled exceptions.
        /// </summary>
        private void RegisterUnhandledExceptionHandlers()
        {
            // メインの Dispatcher が受け止めた例外。知らせたうえで Handled を立て、常駐を続ける。
            // Exceptions caught by the main Dispatcher. Notify the user, then mark them handled to keep running.
            DispatcherUnhandledException += (_, args) =>
            {
                Log("UI", args.Exception);
                args.Handled = true;
                MessageBox.Show(string.Format(Strings.UnexpectedError, args.Exception.Message),
                    Strings.ErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
            };

            // Dispatcher を経由しない例外。ここに来た時点でプロセスの終了は止められないので、記録だけにする。
            // Exceptions that bypass the Dispatcher. The process cannot be kept alive here, so only record them.
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
                Log(args.IsTerminating ? "Fatal" : "NonFatal", args.ExceptionObject as Exception);

            // 待たれずに失敗した Task の例外。GC の後で呼ばれるため、記録して観測済みにする。
            // Exceptions from faulted Tasks nobody awaited. Raised after GC; record them and mark them observed.
            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                Log("Unobserved", args.Exception);
                args.SetObserved();
            };
        }

        /// <summary>
        /// 未処理の例外を記録する。
        /// Records an unhandled exception.
        /// </summary>
        private static void Log(string kind, Exception? exception)
            => Trace.WriteLine($"[{kind}] {exception}");

        /// <summary>
        /// アプリケーション終了時に Mutex を解放する。
        /// Releases the mutex on application exit.
        /// </summary>
        protected override void OnExit(ExitEventArgs e)
        {
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
            base.OnExit(e);
        }
    }
}
