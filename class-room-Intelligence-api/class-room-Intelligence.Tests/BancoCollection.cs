#region REFERENCES
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// As classes de teste compartilham UM banco. xUnit roda classes em paralelo
    /// por padrao, e varias limpando o mesmo banco ao mesmo tempo produziriam
    /// falhas fantasma. A collection serializa: um teste por vez toca o banco.
    /// </summary>
    [CollectionDefinition("Banco", DisableParallelization = true)]
    public sealed class BancoCollection { }
}
