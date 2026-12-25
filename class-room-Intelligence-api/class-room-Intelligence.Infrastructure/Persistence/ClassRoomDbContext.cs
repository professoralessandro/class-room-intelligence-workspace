#region REFERENCES
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Domain.Entities.Usuarios;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Persistence
{
    /// <summary>
    /// Contexto EF Core do Class Room Intelligence.
    ///
    /// Dois schemas, como no balcao-Intelligence (que usa USUARIO/dbo):
    ///   USUARIO -> contas e perfis;
    ///   ESCOLA  -> dominio pedagogico (projetos, classes, aulas...).
    ///
    /// A separacao nao e estetica: permite dar permissao de leitura no schema
    /// USUARIO a um servico e negar ESCOLA (e vice-versa) sem VIEW.
    /// </summary>
    public sealed class ClassRoomDbContext : DbContext
    {
        public ClassRoomDbContext(DbContextOptions<ClassRoomDbContext> options) : base(options) { }

        public DbSet<Usuario> Usuarios => Set<Usuario>();

        public DbSet<Projeto> Projetos => Set<Projeto>();
        public DbSet<Classe> Classes => Set<Classe>();
        public DbSet<Matricula> Matriculas => Set<Matricula>();
        public DbSet<AlunoProjeto> AlunoProjetos => Set<AlunoProjeto>();
        public DbSet<ProjetoProfessor> ProjetoProfessores => Set<ProjetoProfessor>();
        public DbSet<AulaProfessor> AulaProfessores => Set<AulaProfessor>();
        public DbSet<Aula> Aulas => Set<Aula>();
        public DbSet<AulaMaterial> AulaMateriais => Set<AulaMaterial>();
        public DbSet<AulaComentario> AulaComentarios => Set<AulaComentario>();
        public DbSet<AulaAluno> AulaAlunos => Set<AulaAluno>();
        public DbSet<AulaProgresso> AulaProgressos => Set<AulaProgresso>();
        public DbSet<AlunoComentario> AlunoComentarios => Set<AlunoComentario>();

        /// <summary>Dossie vocal (CRI-012): secoes/itens/conjuntos dinamicos e respostas.</summary>
        public DbSet<DossieTipo> DossieTipos => Set<DossieTipo>();
        public DbSet<DossieVocal> DossieVocais => Set<DossieVocal>();
        public DbSet<DossieVocalSecao> DossieVocalSecoes => Set<DossieVocalSecao>();
        public DbSet<DossieVocalItem> DossieVocalItens => Set<DossieVocalItem>();
        public DbSet<DossieVocalConjunto> DossieVocalConjuntos => Set<DossieVocalConjunto>();
        public DbSet<DossieVocalResposta> DossieVocalRespostas => Set<DossieVocalResposta>();
        public DbSet<DossieVocalSessao> DossieVocalSessoes => Set<DossieVocalSessao>();

        /// <summary>Formulario (prova/questionario) da aula e as respostas/notas.</summary>
        public DbSet<AulaFormulario> AulaFormularios => Set<AulaFormulario>();
        public DbSet<PerguntaAulaFormulario> AulaFormularioPerguntas => Set<PerguntaAulaFormulario>();
        public DbSet<OpcaoAulaFormulario> AulaFormularioOpcoes => Set<OpcaoAulaFormulario>();
        public DbSet<RespostaAulaFormulario> AulaFormularioRespostas => Set<RespostaAulaFormulario>();
        public DbSet<RespostaAulaFormularioItem> AulaFormularioRespostasItens => Set<RespostaAulaFormularioItem>();

        /// <summary>Idempotencia do lembrete de e-mail (CRI-007).</summary>
        public DbSet<LembreteAulaEnviado> LembretesAulaEnviados => Set<LembreteAulaEnviado>();

        /// <summary>Trilha de auditoria das escritas (RN09).</summary>
        public DbSet<LogAuditoria> LogsAuditoria => Set<LogAuditoria>();

        /// <summary>Fila de saida do WhatsApp (RN08).</summary>
        public DbSet<MensagemWhatsApp> WhatsAppMensagens => Set<MensagemWhatsApp>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // -------------------------------------------------------------
            // USUARIO
            // -------------------------------------------------------------
            modelBuilder.Entity<Usuario>(e =>
            {
                e.HasKey(x => x.Id);
                e.HasIndex(x => x.Email).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            });

            // -------------------------------------------------------------
            // ESCOLA
            // -------------------------------------------------------------
            modelBuilder.Entity<Projeto>(e =>
            {
                e.HasIndex(x => new { x.ProfessorId, x.Nome }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                // Preco e dinheiro: decimal(10,2), nunca double.
                e.Property(x => x.Preco).HasColumnType("decimal(10,2)");
                // Carga em HORAS com 1 decimal (6,1 aceita ate 99999.9 h).
                e.Property(x => x.CargaHoraria).HasPrecision(6, 1);
                // Data (sem hora): a vitrine compara datas, nao instantes.
                e.Property(x => x.DataInicio).HasColumnType("date");
                e.Property(x => x.DataFim).HasColumnType("date");
                e.HasMany(x => x.Classes)
                    .WithOne(x => x.Projeto)
                    .HasForeignKey(x => x.ProjetoId)
                    .OnDelete(DeleteBehavior.Restrict);   // exclusao logica, nunca cascade
                e.HasMany(x => x.Alunos)
                    .WithOne(x => x.Projeto)
                    .HasForeignKey(x => x.ProjetoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AlunoProjeto>(e =>
            {
                // Um aluno por projeto (vinculo duplicado -> 409).
                e.HasIndex(x => new { x.ProjetoId, x.AlunoId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Projeto)
                    .WithMany(x => x.Alunos)
                    .HasForeignKey(x => x.ProjetoId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AlunoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ProjetoProfessor>(e =>
            {
                // Um professor so co-atura um curso UMA vez.
                e.HasIndex(x => new { x.ProjetoId, x.ProfessorId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Projeto)
                    .WithMany(x => x.Professores)
                    .HasForeignKey(x => x.ProjetoId)
                    .OnDelete(DeleteBehavior.Cascade);   // vinculo morre com o curso (diferente das classes)
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.ProfessorId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Classe>(e =>
            {
                e.HasIndex(x => new { x.ProjetoId, x.Nome }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Projeto)
                    .WithMany(x => x.Classes)
                    .HasForeignKey(x => x.ProjetoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Matricula>(e =>
            {
                // Um aluno por classe (RN: matricula duplicada -> 409).
                e.HasIndex(x => new { x.ClasseId, x.AlunoId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Classe)
                    .WithMany(x => x.Matriculas)
                    .HasForeignKey(x => x.ClasseId)
                    .OnDelete(DeleteBehavior.Restrict);
                // Dono da matricula e gente: liga o AlunoId (GUID) a Usuario.Id.
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AlunoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Aula>(e =>
            {
                // Uma aula por data dentro da classe (DataAula duplicada -> 409).
                e.HasIndex(x => new { x.ClasseId, x.DataAula }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                // Mesma precisao da carga do curso: decimal em horas.
                e.Property(x => x.CargaHoraria).HasPrecision(6, 1);
                // Estreia por DATA: o aluno ve a aula a partir do dia, sem hora.
                e.Property(x => x.DataEstreia).HasColumnType("date");
                // Aulas existentes entram como estreia imediata (ver migration).
                e.Property(x => x.EstreiaImediata).HasDefaultValue(true);
                e.HasOne(x => x.Classe)
                    .WithMany(x => x.Aulas)
                    .HasForeignKey(x => x.ClasseId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AulaProfessor>(e =>
            {
                // Um professor so figura uma vez por aula.
                e.HasIndex(x => new { x.AulaId, x.ProfessorId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Aula)
                    .WithMany(x => x.Professores)
                    .HasForeignKey(x => x.AulaId)
                    .OnDelete(DeleteBehavior.Cascade);   // vinculo de professor morre com a aula
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.ProfessorId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AulaMaterial>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Aula)
                    .WithMany(x => x.Materiais)
                    .HasForeignKey(x => x.AulaId)
                    .OnDelete(DeleteBehavior.Cascade);    // material morre com a aula
                // ConteudoValido e [NotMapped]: a invariante ArquivoFileId XOR
                // UrlExterna e validada no servico, nao no banco -- um CHECK
                // exigiria migration manual e o EF nao a expressa.
            });

            modelBuilder.Entity<AulaComentario>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Aula)
                    .WithMany(x => x.Comentarios)
                    .HasForeignKey(x => x.AulaId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(x => new { x.AulaId, x.Visibilidade });
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AutorId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AulaAluno>(e =>
            {
                e.HasIndex(x => new { x.AulaId, x.AlunoId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Aula)
                    .WithMany(x => x.Destinatarios)
                    .HasForeignKey(x => x.AulaId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AlunoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AulaProgresso>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                // Uma linha por (aula, aluno): a conclusao/nota e unica.
                e.HasIndex(x => new { x.AulaId, x.AlunoId }).IsUnique();
                e.HasOne(x => x.Aula)
                    .WithMany()
                    .HasForeignKey(x => x.AulaId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AlunoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AlunoComentario>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasIndex(x => new { x.AlunoId, x.Visibilidade });
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AlunoId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AutorId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // -------------------------------------------------------------
            // TIPOS DE DOSSIE (CRI-012) -- menu "Dossie" generico
            // -------------------------------------------------------------
            modelBuilder.Entity<DossieTipo>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasIndex(x => x.Codigo).IsUnique();
                e.HasIndex(x => x.Ordem);
            });

            // -------------------------------------------------------------
            // DOSSIE VOCAL (CRI-012) -- conteudo DINAMICO
            // -------------------------------------------------------------
            modelBuilder.Entity<DossieVocal>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasIndex(x => new { x.AlunoId, x.ProjetoId, x.Ativo });
                e.HasIndex(x => new { x.ProjetoId, x.AlunoId });
                e.HasOne(x => x.Projeto)
                    .WithMany()
                    .HasForeignKey(x => x.ProjetoId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Tipo)
                    .WithMany()
                    .HasForeignKey(x => x.DossieTipoId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AlunoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<DossieVocalSecao>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                // O nome e unico DENTRO do tipo: tipos distintos podem ter uma
                // secao com o mesmo nome sem conflito.
                e.HasIndex(x => new { x.DossieTipoId, x.Nome }).IsUnique()
                    .HasFilter("[DossieTipoId] IS NOT NULL");
                e.HasIndex(x => x.Ordem);
                e.HasOne(x => x.DossieTipo)
                    .WithMany()
                    .HasForeignKey(x => x.DossieTipoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<DossieVocalItem>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                // O nome e unico DENTRO da secao (mesma secao do tipo).
                e.HasIndex(x => new { x.SecaoId, x.Nome }).IsUnique();
                e.HasOne(x => x.Secao)
                    .WithMany(x => x.Itens)
                    .HasForeignKey(x => x.SecaoId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<DossieVocalConjunto>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasIndex(x => x.Nome).IsUnique();
                e.HasIndex(x => x.Ordem);
            });

            modelBuilder.Entity<DossieVocalResposta>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                // Uma celula por (aluno, conjunto, item): atualizar = upsert.
                e.HasIndex(x => new { x.AlunoId, x.ConjuntoId, x.ItemId }).IsUnique()
                    .HasFilter("[ItemId] IS NOT NULL");
                e.HasIndex(x => new { x.AlunoId, x.ConjuntoId, x.ItemNome });
                e.HasOne<DossieVocalItem>()
                    .WithMany()
                    .HasForeignKey(x => x.ItemId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne<DossieVocalConjunto>()
                    .WithMany()
                    .HasForeignKey(x => x.ConjuntoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<DossieVocalSessao>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasIndex(x => new { x.DossieId, x.Ordem });
                e.HasOne(x => x.Dossie)
                    .WithMany(x => x.Sessoes)
                    .HasForeignKey(x => x.DossieId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // -------------------------------------------------------------
            // FORMULARIO DA AULA (prova/questionario) + NOTA OPCIONAL
            // -------------------------------------------------------------
            modelBuilder.Entity<AulaFormulario>(e =>
            {
                // Um formulario por aula: a aula e prova OU questionario, nao os dois.
                e.HasIndex(x => x.AulaId).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.Property(x => x.NotaMaxima).HasPrecision(6, 2);
                e.HasOne(x => x.Aula)
                    .WithOne(x => x.Formulario)
                    .HasForeignKey<AulaFormulario>(x => x.AulaId)
                    .OnDelete(DeleteBehavior.Cascade);   // o formulario morre com a aula
            });

            modelBuilder.Entity<PerguntaAulaFormulario>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Formulario)
                    .WithMany(x => x.Perguntas)
                    .HasForeignKey(x => x.FormularioId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<OpcaoAulaFormulario>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Pergunta)
                    .WithMany(x => x.Opcoes)
                    .HasForeignKey(x => x.PerguntaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<RespostaAulaFormulario>(e =>
            {
                // Uma resposta por (formulario, aluno): reenviar sobrescreve.
                e.HasIndex(x => new { x.FormularioId, x.AlunoId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.Property(x => x.Nota).HasPrecision(6, 2);
                e.HasOne(x => x.Formulario)
                    .WithMany()
                    .HasForeignKey(x => x.FormularioId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AlunoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<RespostaAulaFormularioItem>(e =>
            {
                // Uma resposta por (resposta, pergunta).
                e.HasIndex(x => new { x.RespostaId, x.PerguntaId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.Property(x => x.ValorNumero).HasPrecision(18, 4);
                // A opcao escolhida NAO pode ser apagada enquanto a resposta a
                // referenciar: Restrict, e o servico trata removidas como nula.
                e.HasOne(x => x.Resposta)
                    .WithMany(x => x.Itens)
                    .HasForeignKey(x => x.RespostaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // -------------------------------------------------------------
            // LEMBRETE DE AULA POR E-MAIL (CRI-007)
            // -------------------------------------------------------------
            modelBuilder.Entity<LembreteAulaEnviado>(e =>
            {
                // A garantia de "um e-mail por (aula, aluno)" e do BANCO, nao do
                // job: dois workers em paralelo so conseguem um INSERT.
                e.HasIndex(x => new { x.AulaId, x.AlunoId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne<Aula>()
                    .WithMany()
                    .HasForeignKey(x => x.AulaId)
                    .OnDelete(DeleteBehavior.Cascade);   // o registro morre com a aula
                e.HasOne<Usuario>()
                    .WithMany()
                    .HasForeignKey(x => x.AlunoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // -------------------------------------------------------------
            // WHATSAPP (RN08)
            // -------------------------------------------------------------
            modelBuilder.Entity<MensagemWhatsApp>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                // O dispatcher busca exatamente isto: pendentes, mais antigas primeiro.
                e.HasIndex(x => new { x.Situacao, x.CreatedAt });
            });

            // -------------------------------------------------------------
            // AUDITORIA (RN09)
            // -------------------------------------------------------------
            modelBuilder.Entity<LogAuditoria>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                // A consulta da tela de auditoria e sempre "os ultimos".
                e.HasIndex(x => x.CreatedAt);
                e.HasIndex(x => new { x.UsuarioId, x.CreatedAt });
            });
        }
    }
}
