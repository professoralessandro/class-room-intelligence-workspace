#region REFERENCES
using ClassRoomIntelligence.Api.Controllers.Common;
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Controllers
{
    /// <summary>
    /// DOSSIE VOCAL (CRI-012) -- formulario de acompanhamento e evolucao vocal
    /// do aluno em curso de CANTO.
    ///
    /// REGRAS DE ACESSO (a autoridade e o servico; o atributo de role e a
    /// primeira barreira):
    ///   RN80 -- SO ADMIN e PROFESSOR. O ALUNO recebe 403 em QUALQUER rota,
    ///           inclusive GET: a dossie e documento pedagogico interno.
    ///   RN81 -- o dossie so e criado quando o curso tem Categoria "Canto" e o
    ///           aluno esta vinculado a ele (vinculo de curso ou matricula em turma).
    ///   RN82 -- o professor so opera nos cursos dele (dono/co-atuante/responsavel).
    ///
    /// O catalogo (secoes, parametros e conjuntos) e editavel: o frontend monta
    /// a grade a partir dele -- nada e fixo no template.
    /// </summary>
    [Route("api/dossies-vocais"), Authorize(Roles = "ADMIN,PROFESSOR")]
    public sealed class DossiesVocaisController : CommonController
    {
        private readonly IDossieVocalService _service;
        public DossiesVocaisController(IDossieVocalService service) => _service = service;

        // =====================================================================
        // TIPOS DE DOSSIE (o menu "Dossie" e generico; hoje so VOCAL)
        // =====================================================================

        /// <summary>Tipos ativos; <c>?disponiveis=true</c> = so os que tem formulario.</summary>
        [HttpGet("tipos")]
        public async Task<ActionResult<IReadOnlyList<DossieTipoDto>>> Tipos(
            [FromQuery] bool somenteDisponiveis, CancellationToken ct)
            => Ok(await _service.TiposAsync(somenteDisponiveis, Escopo, ct));

        [HttpPost("tipos")]
        public async Task<ActionResult<DossieTipoDto>> CriarTipo([FromBody] DossieTipoRequestDto dto, CancellationToken ct)
            => Ok(await _service.CriarTipoAsync(dto, Escopo, ct));

        /// <summary>
        /// CRI-013: cria o tipo JA COM O FORMULARIO (secoes e itens livres, os
        /// nomes sao do gestor). Tipo novo nasce com secoes proprias e nao
        /// altera o VOCAL nem os dossies existentes.
        /// </summary>
        [HttpPost("tipos/com-formulario")]
        public async Task<ActionResult<DossieTipoDto>> CriarTipoComFormulario(
            [FromBody] DossieTipoComFormularioRequestDto dto, CancellationToken ct)
            => Ok(await _service.CriarTipoComFormularioAsync(dto, Escopo, ct));

        /// <summary>Substitui (logicamente) o formulario de um tipo existente.</summary>
        [HttpPut("tipos/{id:guid}/formulario")]
        public async Task<ActionResult<DossieCatalogoDto>> SalvarFormularioTipo(
            Guid id, [FromBody] DossieFormularioRequestDto dto, CancellationToken ct)
            => Ok(await _service.SalvarFormularioTipoAsync(id, dto, Escopo, ct));

        [HttpPut("tipos/{id:guid}")]
        public async Task<ActionResult<DossieTipoDto>> AtualizarTipo(Guid id, [FromBody] DossieTipoRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarTipoAsync(id, dto, Escopo, ct));

        [HttpDelete("tipos/{id:guid}")]
        public async Task<IActionResult> RemoverTipo(Guid id, CancellationToken ct)
        {
            await _service.RemoverTipoAsync(id, Escopo, ct);
            return NoContent();
        }

        // =====================================================================
        // CATALOGO DINAMICO
        // =====================================================================

        /// <summary>
        /// Secoes, parametros, conjuntos (colunas) e listas de apoio do tipo de
        /// dossie. Sem filtro = tipo VOCAL; <c>?categoriaCurso=Canto</c> resolve
        /// pelo curso.
        /// </summary>
        [HttpGet("catalogo")]
        public async Task<ActionResult<DossieCatalogoDto>> Catalogo(
            [FromQuery] Guid? dossieTipoId, [FromQuery] string? categoriaCurso, CancellationToken ct)
            => Ok(await _service.CatalogoAsync(Escopo, dossieTipoId, categoriaCurso, ct));

        [HttpPost("catalogo/secoes")]
        public async Task<ActionResult<DossieSecaoDto>> CriarSecao([FromBody] DossieSecaoRequestDto dto, CancellationToken ct)
            => Ok(await _service.CriarSecaoAsync(dto, Escopo, ct));

        [HttpPut("catalogo/secoes/{id:guid}")]
        public async Task<ActionResult<DossieSecaoDto>> AtualizarSecao(Guid id, [FromBody] DossieSecaoRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarSecaoAsync(id, dto, Escopo, ct));

        [HttpDelete("catalogo/secoes/{id:guid}")]
        public async Task<IActionResult> RemoverSecao(Guid id, CancellationToken ct)
        {
            await _service.RemoverSecaoAsync(id, Escopo, ct);
            return NoContent();
        }

        [HttpPost("catalogo/itens")]
        public async Task<ActionResult<DossieItemDto>> CriarItem([FromBody] DossieItemRequestDto dto, CancellationToken ct)
            => Ok(await _service.CriarItemAsync(dto, Escopo, ct));

        [HttpPut("catalogo/itens/{id:guid}")]
        public async Task<ActionResult<DossieItemDto>> AtualizarItem(Guid id, [FromBody] DossieItemRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarItemAsync(id, dto, Escopo, ct));

        [HttpDelete("catalogo/itens/{id:guid}")]
        public async Task<IActionResult> RemoverItem(Guid id, CancellationToken ct)
        {
            await _service.RemoverItemAsync(id, Escopo, ct);
            return NoContent();
        }

        [HttpPost("catalogo/conjuntos")]
        public async Task<ActionResult<DossieConjuntoDto>> CriarConjunto([FromBody] DossieConjuntoRequestDto dto, CancellationToken ct)
            => Ok(await _service.CriarConjuntoAsync(dto, Escopo, ct));

        [HttpPut("catalogo/conjuntos/{id:guid}")]
        public async Task<ActionResult<DossieConjuntoDto>> AtualizarConjunto(Guid id, [FromBody] DossieConjuntoRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarConjuntoAsync(id, dto, Escopo, ct));

        [HttpDelete("catalogo/conjuntos/{id:guid}")]
        public async Task<IActionResult> RemoverConjunto(Guid id, CancellationToken ct)
        {
            await _service.RemoverConjuntoAsync(id, Escopo, ct);
            return NoContent();
        }

        // =====================================================================
        // DOSSIES
        // =====================================================================

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<DossieResumoDto>>> Listar(
            [FromQuery] Guid? projetoId, [FromQuery] Guid? alunoId, CancellationToken ct)
            => Ok(await _service.ListarAsync(projetoId, alunoId, Escopo, ct));

        /// <summary>
        /// Situacao do aluno: em quais cursos de CANTO ele esta (onde a dossie e
        /// liberada) e se ja existe dossie. O botao da tela usa isto.
        /// </summary>
        [HttpGet("aluno/{alunoId:guid}")]
        public async Task<ActionResult<DossieAlunoDisponibilidadeDto>> Disponibilidade(Guid alunoId, CancellationToken ct)
            => Ok(await _service.DisponibilidadeDoAlunoAsync(alunoId, Escopo, ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<DossieVocalDto>> Obter(Guid id, CancellationToken ct)
            => Ok(await _service.ObterAsync(id, Escopo, ct));

        [HttpPost]
        public async Task<ActionResult<DossieVocalDto>> Criar([FromBody] DossieVocalCriarRequestDto dto, CancellationToken ct)
        {
            var criado = await _service.CriarAsync(dto, Escopo, ct);
            return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
        }

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<DossieVocalDto>> Atualizar(Guid id, [FromBody] DossieVocalRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarAsync(id, dto, Escopo, ct));

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Remover(Guid id, CancellationToken ct)
        {
            await _service.RemoverAsync(id, Escopo, ct);
            return NoContent();
        }

        // =====================================================================
        // SESSOES (secao 6 -- acompanhamento das aulas)
        // =====================================================================

        [HttpPost("{id:guid}/sessoes")]
        public async Task<ActionResult<DossieSessaoDto>> AdicionarSessao(Guid id, [FromBody] DossieSessaoRequestDto dto, CancellationToken ct)
            => Ok(await _service.AdicionarSessaoAsync(id, dto, Escopo, ct));

        [HttpPut("{id:guid}/sessoes/{sessaoId:guid}")]
        public async Task<ActionResult<DossieSessaoDto>> AtualizarSessao(Guid id, Guid sessaoId, [FromBody] DossieSessaoRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarSessaoAsync(id, sessaoId, dto, Escopo, ct));

        [HttpDelete("{id:guid}/sessoes/{sessaoId:guid}")]
        public async Task<IActionResult> RemoverSessao(Guid id, Guid sessaoId, CancellationToken ct)
        {
            await _service.RemoverSessaoAsync(id, sessaoId, Escopo, ct);
            return NoContent();
        }
    }
}
