#region REFERENCES
using ClassRoomIntelligence.Api.Controllers.Common;
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Controllers
{
    [Route("api/projetos")]
    public sealed class ProjetosController : CommonController
    {
        private readonly IProjetoService _service;
        public ProjetosController(IProjetoService service) => _service = service;

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ProjetoDto>>> Listar([FromQuery] string? categoria, CancellationToken ct)
            => Ok(await _service.ListarAsync(Escopo, categoria, ct));

        /// <summary>Valores para o filtro da vitrine (ex.: Matematica, Informatica).</summary>
        [HttpGet("categorias")]
        public async Task<ActionResult<IReadOnlyList<string>>> Categorias(CancellationToken ct)
            => Ok(await _service.CategoriasAsync(Escopo, ct));

        /// <summary>
        /// Opcoes do SELECT de categoria no formulario: os tipos de curso
        /// conhecidos + as categorias ja usadas nos cursos visiveis.
        /// </summary>
        [HttpGet("categorias-conhecidas")]
        public async Task<ActionResult<IReadOnlyList<string>>> CategoriasConhecidas(CancellationToken ct)
            => Ok(await _service.CategoriasConhecidasAsync(Escopo, ct));

        [HttpPost]
        public async Task<ActionResult<ProjetoDto>> Criar([FromBody] ProjetoRequestDto dto, CancellationToken ct)
        {
            var criado = await _service.CriarAsync(dto, Escopo, ct);
            return CreatedAtAction(nameof(Listar), new { id = criado.Id }, criado);
        }

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ProjetoDto>> Atualizar(Guid id, [FromBody] ProjetoRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarAsync(id, dto, Escopo, ct));
    }

    [Route("api/classes")]
    public sealed class ClassesController : CommonController
    {
        private readonly IClasseService _service;
        public ClassesController(IClasseService service) => _service = service;

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ClasseDto>>> Listar([FromQuery] Guid projetoId, CancellationToken ct)
            => Ok(await _service.ListarAsync(projetoId, Escopo, ct));

        /// <summary>CRI-014: todas as turmas dos cursos visiveis (tela "Turmas").</summary>
        [HttpGet("todas")]
        public async Task<ActionResult<IReadOnlyList<ClasseDto>>> Todas(CancellationToken ct)
            => Ok(await _service.ListarTodasAsync(Escopo, ct));

        [HttpPost]
        public async Task<ActionResult<ClasseDto>> Criar([FromBody] ClasseRequestDto dto, CancellationToken ct)
            => Ok(await _service.CriarAsync(dto, Escopo, ct));

        /// <summary>Edita nome/ano/semestre/turno da turma (o curso nao muda).</summary>
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ClasseDto>> Atualizar(Guid id, [FromBody] ClasseRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarAsync(id, dto, Escopo, ct));

        /// <summary>Desativa a turma (logico); exige que nao haja alunos ativos.</summary>
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Desativar(Guid id, CancellationToken ct)
        {
            await _service.DesativarAsync(id, Escopo, ct);
            return NoContent();
        }

        [HttpGet("{id:guid}/alunos")]
        public async Task<ActionResult<IReadOnlyList<AlunoResumoDto>>> Alunos(Guid id, CancellationToken ct)
            => Ok(await _service.ListarAlunosAsync(id, Escopo, ct));

        /// <summary>
        /// CRI-014: alunos vinculados ao CURSO da turma, com `outraTurma` (turma do
        /// mesmo curso em que ja esta ativo) e `nestaTurma` -- e a fonte do select
        /// de matricula com o bloqueio "aluno nao se repete no curso" (RN100).
        /// </summary>
        [HttpGet("{id:guid}/alunos-elegiveis")]
        public async Task<ActionResult<IReadOnlyList<AlunoElegivelDto>>> AlunosElegiveis(Guid id, CancellationToken ct)
            => Ok(await _service.AlunosElegiveisAsync(id, Escopo, ct));

        [HttpPost("{id:guid}/matriculas")]
        public async Task<IActionResult> Matricular(Guid id, [FromBody] MatriculaRequestDto dto, CancellationToken ct)
        {
            await _service.MatricularAsync(id, dto.AlunoId, Escopo, ct);
            return NoContent();
        }

        [HttpDelete("{id:guid}/matriculas/{alunoId:guid}")]
        public async Task<IActionResult> Desmatricular(Guid id, Guid alunoId, CancellationToken ct)
        {
            await _service.DesmatricularAsync(id, alunoId, Escopo, ct);
            return NoContent();
        }
    }

    [Route("api/aulas")]
    public sealed class AulasController : CommonController
    {
        private readonly IAulaService _service;
        public AulasController(IAulaService service) => _service = service;

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<AulaDto>>> Listar(
            [FromQuery] Guid? classeId, [FromQuery] DateTime? de, [FromQuery] DateTime? ate, CancellationToken ct)
            => Ok(await _service.ListarAsync(classeId, de, ate, Escopo, ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<AulaDto>> Obter(Guid id, CancellationToken ct)
            => Ok(await _service.ObterAsync(id, Escopo, ct));

        [HttpPost]
        public async Task<ActionResult<AulaDto>> Criar([FromBody] AulaRequestDto dto, CancellationToken ct)
        {
            var criada = await _service.CriarAsync(dto, Escopo, ct);
            return CreatedAtAction(nameof(Obter), new { id = criada.Id }, criada);
        }

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<AulaDto>> Atualizar(Guid id, [FromBody] AulaRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarAsync(id, dto, Escopo, ct));

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Desativar(Guid id, CancellationToken ct)
        {
            await _service.DesativarAsync(id, Escopo, ct);
            return NoContent();
        }

        [HttpGet("calendario")]
        public async Task<ActionResult<IReadOnlyList<EventoCalendarioDto>>> Calendario(
            [FromQuery] Guid classeId, [FromQuery] int ano, [FromQuery] int mes, CancellationToken ct)
            => Ok(await _service.CalendarioAsync(classeId, ano, mes, Escopo, ct));

        [HttpGet("{id:guid}/comentarios")]
        public async Task<ActionResult<IReadOnlyList<ComentarioDto>>> Comentarios(
            Guid id, [FromServices] IComentarioService comentarios, CancellationToken ct)
            => Ok(await comentarios.ListarDaAulaAsync(id, Escopo, ct));

        [HttpPost("{id:guid}/comentarios")]
        public async Task<ActionResult<ComentarioDto>> Comentar(
            Guid id, [FromBody] ComentarioRequestDto dto, [FromServices] IComentarioService comentarios, CancellationToken ct)
            => Ok(await comentarios.ComentarAulaAsync(id, dto, Escopo, ct));

        // ---- RN11: progresso do ALUNO (concluir + avaliar 5 estrelas) ----

        [HttpGet("{id:guid}/progresso")]
        public async Task<ActionResult<ProgressoAulaDto>> Progresso(
            Guid id, [FromServices] IAulaProgressoService progresso, CancellationToken ct)
            => Ok(await progresso.ObterAsync(id, Escopo, ct));

        [HttpPost("{id:guid}/concluir")]
        public async Task<ActionResult<ProgressoAulaDto>> Concluir(
            Guid id, [FromServices] IAulaProgressoService progresso, CancellationToken ct)
            => Ok(await progresso.ConcluirAsync(id, Escopo, ct));

        [HttpPut("{id:guid}/avaliar")]
        public async Task<ActionResult<ProgressoAulaDto>> Avaliar(
            Guid id, [FromBody] AvaliarAulaRequestDto dto, [FromServices] IAulaProgressoService progresso, CancellationToken ct)
            => Ok(await progresso.AvaliarAsync(id, dto, Escopo, ct));

        // ---- FORMULARIO DA AULA (prova/questionario) + NOTA OPCIONAL ----

        /// <summary>Resposta do aluno logado ao formulario (nula se ainda nao respondeu).</summary>
        [HttpGet("{id:guid}/formulario/resposta")]
        public async Task<ActionResult<RespostaFormularioDto>> MinhaResposta(
            Guid id, [FromServices] IFormularioAulaService formulario, CancellationToken ct)
            => Ok(await formulario.ObterMinhaRespostaAsync(id, Escopo, ct));

        /// <summary>Aluno envia as respostas. Reenviar sobrescreve a resposta, nunca a nota.</summary>
        [HttpPost("{id:guid}/formulario/resposta")]
        public async Task<ActionResult<RespostaFormularioDto>> Responder(
            Guid id, [FromBody] ResponderFormularioRequestDto dto,
            [FromServices] IFormularioAulaService formulario, CancellationToken ct)
            => Ok(await formulario.ResponderAsync(id, dto, Escopo, ct));

        /// <summary>Gestor: respostas de todos os alunos, gabarito e pendentes.</summary>
        [HttpGet("{id:guid}/formulario")]
        public async Task<ActionResult<AulaFormularioDetalheDto>> Formulario(
            Guid id, [FromServices] IFormularioAulaService formulario, CancellationToken ct)
            => Ok(await formulario.PainelAsync(id, Escopo, ct));

        /// <summary>Gestor lanca (ou remove, com nota nula) a nota de um aluno.</summary>
        [HttpPut("{id:guid}/formulario/notas/{alunoId:guid}")]
        public async Task<ActionResult<RespostaFormularioPainelDto>> LancarNota(
            Guid id, Guid alunoId, [FromBody] LancarNotaRequestDto dto,
            [FromServices] IFormularioAulaService formulario, CancellationToken ct)
            => Ok(await formulario.LancarNotaAsync(id, alunoId, dto, Escopo, ct));
    }

    [Route("api/comentarios")]
    public sealed class ComentariosController : CommonController
    {
        private readonly IComentarioService _service;
        public ComentariosController(IComentarioService service) => _service = service;

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Remover(Guid id, CancellationToken ct)
        {
            await _service.RemoverAsync(id, Escopo, ct);
            return NoContent();
        }
    }

    [Route("api/alunos")]
    public sealed class AlunosController : CommonController
    {
        private readonly IAlunoService _service;
        public AlunosController(IAlunoService service) => _service = service;

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<AlunoResumoDto>>> Listar([FromQuery] Guid? classeId, CancellationToken ct)
            => Ok(await _service.ListarAsync(classeId, Escopo, ct));

        // O id do ALUNO e Usuario.Id (GUID): as rotas de pessoa usam {id:guid}.
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<AlunoDetalheDto>> Obter(Guid id, CancellationToken ct)
            => Ok(await _service.ObterAsync(id, Escopo, ct));

        [HttpGet("{id:guid}/comentarios")]
        public async Task<ActionResult<IReadOnlyList<ComentarioAlunoDto>>> Comentarios(Guid id, CancellationToken ct)
            => Ok(await _service.ListarComentariosAsync(id, Escopo, ct));

        [HttpPost("{id:guid}/comentarios")]
        public async Task<ActionResult<ComentarioAlunoDto>> Comentar(Guid id, [FromBody] ComentarioRequestDto dto, CancellationToken ct)
            => Ok(await _service.ComentarAsync(id, dto, Escopo, ct));

        /// <summary>Inicia a conversa por WhatsApp (RN08). A mensagem vai para a
        /// outbox e o envio e assincrono -- a resposta e 202, nao 200: o chat
        /// ainda nao saiu, foi aceito.</summary>
        [HttpPost("{id:guid}/conversa")]
        public async Task<ActionResult<ConversaResponseDto>> Conversa(
            Guid id, [FromBody] ConversaRequestDto dto, [FromServices] IConversaService conversa, CancellationToken ct)
            => Accepted(await conversa.IniciarAsync(id, dto, Escopo, ct));
    }
}
