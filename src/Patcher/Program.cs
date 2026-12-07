using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

// ghosthost-patcher: parchea TU copia de TerrariaServer.exe para que una Nintendo Switch pueda unirse
// a un servidor dedicado. No contiene ni distribuye codigo de Terraria.
static class Program
{
    const string ExpectedVersion = "1.4.6.2";
    const int ExitOk = 0, ExitError = 1, ExitVersion = 2, ExitAlreadyPatched = 3, ExitStructure = 4;

    static int Main(string[] args)
    {
        string path = null;
        bool check = false, restore = false, force = false;
        foreach (var a in args)
        {
            if (a == "--check") check = true;
            else if (a == "--restore") restore = true;
            else if (a == "--force") force = true;
            else if (a == "-h" || a == "--help") return Usage(ExitOk);
            else if (a.StartsWith("--")) { Console.Error.WriteLine("Opcion desconocida: " + a); return Usage(ExitError); }
            else path = a;
        }
        if (path == null) return Usage(ExitError);
        path = Path.GetFullPath(path);
        if (!File.Exists(path)) { Console.Error.WriteLine("No existe: " + path); return ExitError; }
        string dir = Path.GetDirectoryName(path);
        string backup = path + ".original";
        string dllOut = Path.Combine(dir, "GhostHost.dll");

        if (restore) return Restore(path, backup, dllOut);

        ModuleDefinition mod;
        try { mod = Load(path, dir); }
        catch (Exception e) { Console.Error.WriteLine("No se pudo leer el ensamblado: " + e.Message); return ExitError; }

        var version = mod.Assembly.Name.Version.ToString();
        bool patched = mod.AssemblyReferences.Any(r => r.Name == "GhostHost");
        Console.WriteLine("Archivo:  " + path);
        Console.WriteLine("Version:  " + version + (version == ExpectedVersion ? " (soportada)" : " (se espera " + ExpectedVersion + ")"));
        Console.WriteLine("Estado:   " + (patched ? "YA PARCHEADO" : "sin parchear"));

        string why = null;
        bool shapeOk = patched || CheckStructure(mod, out why);
        Console.WriteLine("Metodos:  " + (patched ? "n/a (ya modificados)" : shapeOk ? "estructura esperada" : "NO coincide: " + why));
        if (check) return patched ? ExitAlreadyPatched : (shapeOk && version == ExpectedVersion ? ExitOk : ExitVersion);

        if (patched) { Console.Error.WriteLine("\nYa esta parcheado. No se hace nada (usa --restore para volver al original)."); return ExitAlreadyPatched; }
        if (version != ExpectedVersion && !force)
        {
            Console.Error.WriteLine("\nVersion no soportada. Este parche solo esta verificado con " + ExpectedVersion + ". (--force lo salta, bajo tu riesgo.)");
            return ExitVersion;
        }
        if (!shapeOk) { Console.Error.WriteLine("\nLos metodos no tienen la forma esperada; no se parchea."); return ExitStructure; }

        byte[] ghost;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("GhostHost.dll"))
        {
            if (s == null) { Console.Error.WriteLine("Este ejecutable no trae GhostHost.dll incrustado (compilalo con build.sh)."); return ExitError; }
            using (var ms = new MemoryStream()) { s.CopyTo(ms); ghost = ms.ToArray(); }
        }

        Apply(mod, ModuleDefinition.ReadModule(new MemoryStream(ghost)));

        if (!File.Exists(backup)) { File.Copy(path, backup); Console.WriteLine("\nRespaldo: " + backup); }
        else Console.WriteLine("\nRespaldo ya existente (no se toca): " + backup);

        string tmp = path + ".tmp";
        try { mod.Write(tmp); File.Move(tmp, path, true); }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        File.WriteAllBytes(dllOut, ghost);
        Console.WriteLine("Parcheado:   " + path);
        Console.WriteLine("Copiado:     " + dllOut);
        Console.WriteLine("\nListo. Reinicia el servidor. Con una Switch debe aparecer en consola:\n  [GhostHost] anfitrion virtual enviado al jugador N (Switch)");
        Console.WriteLine("Para desactivarlo sin reinstalar: crea un archivo vacio 'ghosthost.off' junto al servidor.");
        return ExitOk;
    }

    static int Usage(int code)
    {
        (code == ExitOk ? Console.Out : Console.Error).WriteLine(
@"ghosthost-patcher <ruta/a/TerrariaServer.exe> [--check] [--restore] [--force]

  (sin opciones)  parchea el .exe en el sitio: guarda TerrariaServer.exe.original y copia GhostHost.dll
  --check         solo informa version y estado; no cambia nada
  --restore       vuelve al .exe original (desde .original) y borra GhostHost.dll
  --force         salta la comprobacion de version (la de estructura se mantiene)
Detén el servidor antes de parchear.");
        return code;
    }

    static ModuleDefinition Load(string path, string dir)
    {
        var res = new DefaultAssemblyResolver();
        res.AddSearchDirectory(dir);
        var meta = new TolerantResolver(res);
        // se lee desde memoria para poder reescribir el mismo archivo despues
        var mod = ModuleDefinition.ReadModule(new MemoryStream(File.ReadAllBytes(path)), new ReaderParameters { AssemblyResolver = res, MetadataResolver = meta });
        meta.Learn(mod);
        return mod;
    }

    // Cecil necesita resolver los tipos enum de los valores por defecto de parametros al escribir.
    // Si el exe referencia ensamblados que no estan junto a el (p. ej. XNA en la carpeta de Steam en Windows),
    // se fabrica un enum de reemplazo con el tipo subyacente de la constante. No se escribe en el resultado.
    sealed class TolerantResolver : MetadataResolver
    {
        readonly Dictionary<string, TypeReference> under = new Dictionary<string, TypeReference>();
        readonly Dictionary<string, TypeDefinition> stubs = new Dictionary<string, TypeDefinition>();
        ModuleDefinition mod;
        public TolerantResolver(IAssemblyResolver r) : base(r) { }

        public void Learn(ModuleDefinition m)
        {
            mod = m;
            foreach (var t in m.GetTypes())
                foreach (var meth in t.Methods)
                    foreach (var prm in meth.Parameters)
                        if (prm.HasConstant && prm.Constant != null && !prm.ParameterType.IsPrimitive)
                            under[prm.ParameterType.FullName] = Prim(m, prm.Constant.GetType());
        }

        static TypeReference Prim(ModuleDefinition m, Type t)
        {
            var ts = m.TypeSystem;
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Byte: return ts.Byte;
                case TypeCode.SByte: return ts.SByte;
                case TypeCode.Int16: return ts.Int16;
                case TypeCode.UInt16: return ts.UInt16;
                case TypeCode.UInt32: return ts.UInt32;
                case TypeCode.Int64: return ts.Int64;
                case TypeCode.UInt64: return ts.UInt64;
                default: return ts.Int32;
            }
        }

        public override TypeDefinition Resolve(TypeReference type)
        {
            try { var r = base.Resolve(type); if (r != null) return r; }
            catch (AssemblyResolutionException) { }
            TypeDefinition stub;
            if (stubs.TryGetValue(type.FullName, out stub)) return stub;
            stub = new TypeDefinition(type.Namespace, type.Name, Mono.Cecil.TypeAttributes.Public | Mono.Cecil.TypeAttributes.Sealed, mod.ImportReference(typeof(Enum)));
            TypeReference u;
            if (!under.TryGetValue(type.FullName, out u)) u = mod.TypeSystem.Int32;
            stub.Fields.Add(new FieldDefinition("value__", Mono.Cecil.FieldAttributes.Public | Mono.Cecil.FieldAttributes.SpecialName | Mono.Cecil.FieldAttributes.RTSpecialName, u));
            stubs[type.FullName] = stub;
            return stub;
        }
    }

    static MethodDefinition Method(ModuleDefinition m, string type, string name, int nparams)
    {
        var t = m.GetType(type);
        return t == null ? null : t.Methods.SingleOrDefault(x => x.Name == name && x.Parameters.Count == nparams && x.HasBody);
    }

    static bool CheckStructure(ModuleDefinition m, out string why)
    {
        why = null;
        var find = Method(m, "Terraria.Netplay", "FindNextOpenClientSlot", 0);
        var does = Method(m, "Terraria.Netplay", "DoesPlayerSlotCountAsAHost", 1);
        var sync = Method(m, "Terraria.NetMessage", "SyncConnectedPlayer", 1);
        if (find == null || does == null || sync == null) { why = "falta algun metodo (Netplay.FindNextOpenClientSlot / DoesPlayerSlotCountAsAHost, NetMessage.SyncConnectedPlayer)"; return false; }
        var f = find.Body.Instructions;
        if (f.Count < 2 || f[0].OpCode != OpCodes.Ldc_I4_0 || !f[1].OpCode.Code.ToString().StartsWith("Stloc")) { why = "FindNextOpenClientSlot no empieza con 'ldc.i4.0; stloc'"; return false; }
        if (does.ReturnType.FullName != "System.Boolean") { why = "DoesPlayerSlotCountAsAHost no devuelve bool"; return false; }
        var s = sync.Body.Instructions;
        if (s.Count == 0 || s[s.Count - 1].OpCode != OpCodes.Ret) { why = "SyncConnectedPlayer no termina en ret"; return false; }
        if (!s.Any(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == "SyncOnePlayer")) { why = "SyncConnectedPlayer no llama a SyncOnePlayer"; return false; }
        return true;
    }

    static void Apply(ModuleDefinition mod, ModuleDefinition gh)
    {
        var ghType = gh.GetType("GhostHost");
        var isGhost = mod.ImportReference(ghType.Methods.Single(x => x.Name == "IsGhostSlot"));
        var onSynced = mod.ImportReference(ghType.Methods.Single(x => x.Name == "OnSynced"));
        var find = Method(mod, "Terraria.Netplay", "FindNextOpenClientSlot", 0);
        var does = Method(mod, "Terraria.Netplay", "DoesPlayerSlotCountAsAHost", 1);
        var sync = Method(mod, "Terraria.NetMessage", "SyncConnectedPlayer", 1);

        // 1) los jugadores reales empiezan en el slot 1; el 0 queda para el anfitrion virtual
        find.Body.Instructions[0].OpCode = OpCodes.Ldc_I4_1;

        // 2) DoesPlayerSlotCountAsAHost(0) => true mientras el anfitrion virtual este activo
        var il = does.Body.GetILProcessor();
        var first = does.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, isGhost));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse, first));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
        il.InsertBefore(first, il.Create(OpCodes.Ret));

        // 3) GhostHost.OnSynced(plr) antes de cada ret de SyncConnectedPlayer
        var il3 = sync.Body.GetILProcessor();
        foreach (var r in sync.Body.Instructions.Where(x => x.OpCode == OpCodes.Ret).ToList())
        {
            r.OpCode = OpCodes.Ldarg_0; r.Operand = null;   // el ret original puede ser destino de saltos
            var call = il3.Create(OpCodes.Call, onSynced);
            il3.InsertAfter(r, call);
            il3.InsertAfter(call, il3.Create(OpCodes.Ret));
        }
    }

    static int Restore(string path, string backup, string dllOut)
    {
        if (!File.Exists(backup)) { Console.Error.WriteLine("No hay respaldo: " + backup); return ExitError; }
        try
        {
            var m = Load(backup, Path.GetDirectoryName(path));
            if (m.AssemblyReferences.Any(r => r.Name == "GhostHost")) { Console.Error.WriteLine("El respaldo tambien esta parcheado; no se restaura."); return ExitError; }
        }
        catch (Exception e) { Console.Error.WriteLine("Respaldo ilegible: " + e.Message); return ExitError; }
        File.Copy(backup, path, true);
        if (File.Exists(dllOut)) File.Delete(dllOut);
        Console.WriteLine("Restaurado el original en " + path + " (el respaldo .original se conserva).");
        return ExitOk;
    }
}
