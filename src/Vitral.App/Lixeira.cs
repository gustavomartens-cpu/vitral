using System.IO;
using System.Runtime.InteropServices;

namespace Vitral.App;

/// Manda uma pasta para a Lixeira do Windows, ou lança sem apagar nada (spec de excluir perfil, 01/01/2027 §4).
internal static class Lixeira
{
    private const uint Silencioso = 0x4, SemConfirmar = 0x10, PermitirDesfazer = 0x40, SemErroNaTela = 0x400, AvisarSeForApagar = 0x4000, Reciclar = 0x80000;
    private const uint VaiParaALixeira = 0x80; // TSF_DELETE_RECYCLE_IF_POSSIBLE
    private const int Abortar = unchecked((int)0x80004004); // E_ABORT

    public static void Enviar(string pasta)
    {
        var id = typeof(IShellItem).GUID;
        Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(pasta, 0, ref id, out var item));
        var operacao = (IFileOperation)new FileOperation();
        var vigia = new Vigia();
        try
        {
            Marshal.ThrowExceptionForHR(operacao.SetOperationFlags(Silencioso | SemConfirmar | PermitirDesfazer | SemErroNaTela | AvisarSeForApagar | Reciclar));
            Marshal.ThrowExceptionForHR(operacao.DeleteItem(item, vigia));
            int hr = operacao.PerformOperations();
            operacao.GetAnyOperationsAborted(out bool parou);
            if (vigia.SemLixeira) throw new IOException("O Windows não pode usar a Lixeira nessa pasta. Nada foi apagado.");
            if (hr < 0 || vigia.Resultado < 0 || parou)
                throw new IOException("Não deu para mandar o perfil para a Lixeira: um arquivo dele pode estar aberto em outro programa. Nada foi apagado.");
        }
        finally
        {
            Marshal.FinalReleaseComObject(operacao);
            Marshal.FinalReleaseComObject(item);
        }
    }

    /// O Windows avisa antes de apagar: sem a marca da Lixeira, seria de vez, e a operação para aí.
    [ClassInterface(ClassInterfaceType.None)]
    private sealed class Vigia : IFileOperationProgressSink
    {
        public bool SemLixeira { get; private set; }
        public int Resultado { get; private set; }

        public int PreDeleteItem(uint marcas, IShellItem item)
        {
            if ((marcas & VaiParaALixeira) != 0) return 0;
            SemLixeira = true;
            return Abortar;
        }

        public int PostDeleteItem(uint marcas, IShellItem item, int hr, IShellItem? novo) { Resultado = hr; return 0; }

        public int StartOperations() => 0;
        public int FinishOperations(int hr) => 0;
        public int PreRenameItem(uint marcas, IShellItem item, string? nome) => 0;
        public int PostRenameItem(uint marcas, IShellItem item, string? nome, int hr, IShellItem? novo) => 0;
        public int PreMoveItem(uint marcas, IShellItem item, IShellItem destino, string? nome) => 0;
        public int PostMoveItem(uint marcas, IShellItem item, IShellItem destino, string? nome, int hr, IShellItem? novo) => 0;
        public int PreCopyItem(uint marcas, IShellItem item, IShellItem destino, string? nome) => 0;
        public int PostCopyItem(uint marcas, IShellItem item, IShellItem destino, string? nome, int hr, IShellItem? novo) => 0;
        public int PreNewItem(uint marcas, IShellItem destino, string? nome) => 0;
        public int PostNewItem(uint marcas, IShellItem destino, string? nome, string? modelo, uint atributos, int hr, IShellItem? novo) => 0;
        public int UpdateProgress(uint total, uint feito) => 0;
        public int ResetTimer() => 0;
        public int PauseTimer() => 0;
        public int ResumeTimer() => 0;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string caminho, nint contexto, ref Guid id, out IShellItem item);

    [ComImport, Guid("3ad05575-8857-4850-9277-11b85bdb8e09")]
    private class FileOperation;

    // Só passa de um lado para o outro: nenhum método dele é chamado aqui.
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem;

    // A ordem é a do Windows (shobjidl_core.h); os que não se usam só guardam o lugar.
    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperation
    {
        [PreserveSig] int Advise(IFileOperationProgressSink vigia, out uint cookie);
        [PreserveSig] int Unadvise(uint cookie);
        [PreserveSig] int SetOperationFlags(uint marcas);
        void SetProgressMessage();
        void SetProgressDialog();
        void SetProperties();
        void SetOwnerWindow();
        void ApplyPropertiesToItem();
        void ApplyPropertiesToItems();
        void RenameItem();
        void RenameItems();
        void MoveItem();
        void MoveItems();
        void CopyItem();
        void CopyItems();
        [PreserveSig] int DeleteItem(IShellItem item, IFileOperationProgressSink vigia);
        void DeleteItems();
        void NewItem();
        [PreserveSig] int PerformOperations();
        [PreserveSig] int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool parou);
    }

    [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperationProgressSink
    {
        [PreserveSig] int StartOperations();
        [PreserveSig] int FinishOperations(int hr);
        [PreserveSig] int PreRenameItem(uint marcas, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string? nome);
        [PreserveSig] int PostRenameItem(uint marcas, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string? nome, int hr, IShellItem? novo);
        [PreserveSig] int PreMoveItem(uint marcas, IShellItem item, IShellItem destino, [MarshalAs(UnmanagedType.LPWStr)] string? nome);
        [PreserveSig] int PostMoveItem(uint marcas, IShellItem item, IShellItem destino, [MarshalAs(UnmanagedType.LPWStr)] string? nome, int hr, IShellItem? novo);
        [PreserveSig] int PreCopyItem(uint marcas, IShellItem item, IShellItem destino, [MarshalAs(UnmanagedType.LPWStr)] string? nome);
        [PreserveSig] int PostCopyItem(uint marcas, IShellItem item, IShellItem destino, [MarshalAs(UnmanagedType.LPWStr)] string? nome, int hr, IShellItem? novo);
        [PreserveSig] int PreDeleteItem(uint marcas, IShellItem item);
        [PreserveSig] int PostDeleteItem(uint marcas, IShellItem item, int hr, IShellItem? novo);
        [PreserveSig] int PreNewItem(uint marcas, IShellItem destino, [MarshalAs(UnmanagedType.LPWStr)] string? nome);
        [PreserveSig] int PostNewItem(uint marcas, IShellItem destino, [MarshalAs(UnmanagedType.LPWStr)] string? nome, [MarshalAs(UnmanagedType.LPWStr)] string? modelo, uint atributos, int hr, IShellItem? novo);
        [PreserveSig] int UpdateProgress(uint total, uint feito);
        [PreserveSig] int ResetTimer();
        [PreserveSig] int PauseTimer();
        [PreserveSig] int ResumeTimer();
    }
}
