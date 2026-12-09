#region REFERENCES
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Common.Base
{

    /// <summary>
    /// Base de todos os entidades (CRI-001) carregando a chave de RECURSO:
    /// <c>Id</c> inteiro auto-incremento e <c>DataCadastro</c>.
    ///
    /// Por que <c>Id</c> continua <c>int</c>: recursos pedagogicos (projeto,
    /// classe, aula, matricula, material, comentario) NAO colidem com identificadores
    /// externos e uma chave pequena e barata em indice. A PESSOA (usuario) usa GUID
    /// -- ver <see cref="Usuario"/>, que NAO herda deste tipo.
    ///
    /// CreatedAt e nullable porque o banco preenche no INSERT (DEFAULT
    /// GETUTCDATE()); preencher no C# faria o horario depender do fuso do
    /// processo.
    /// </summary>
    public abstract class BaseEntity
    {
        public int Id { get; set; }

        [Column("DataCadastro")]
        public DateTime? CreatedAt { get; set; }
    }
}
