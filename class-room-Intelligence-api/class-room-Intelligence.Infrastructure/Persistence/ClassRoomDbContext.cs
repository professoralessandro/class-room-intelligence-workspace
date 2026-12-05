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
        public DbSet<Aula> Aulas => Set<Aula>();
        public DbSet<AulaMaterial> AulaMateriais => Set<AulaMaterial>();
        public DbSet<AulaComentario> AulaComentarios => Set<AulaComentario>();
        public DbSet<AulaAluno> AulaAlunos => Set<AulaAluno>();
        public DbSet<AlunoComentario> AlunoComentarios => Set<AlunoComentario>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // -------------------------------------------------------------
            // USUARIO
            // -------------------------------------------------------------
            modelBuilder.Entity<Usuario>(e =>
            {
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
                e.HasMany(x => x.Classes)
                    .WithOne(x => x.Projeto)
                    .HasForeignKey(x => x.ProjetoId)
                    .OnDelete(DeleteBehavior.Restrict);   // exclusao logica, nunca cascade
            });

            modelBuilder.Entity<Classe>(e =>
            {
                e.HasIndex(x => new { x.ProjetoId, x.Nome }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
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
            });

            modelBuilder.Entity<Aula>(e =>
            {
                // Uma aula por data dentro da classe (DataAula duplicada -> 409).
                e.HasIndex(x => new { x.ClasseId, x.DataAula }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Classe)
                    .WithMany(x => x.Aulas)
                    .HasForeignKey(x => x.ClasseId)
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
            });

            modelBuilder.Entity<AulaAluno>(e =>
            {
                e.HasIndex(x => new { x.AulaId, x.AlunoId }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasOne(x => x.Aula)
                    .WithMany(x => x.Destinatarios)
                    .HasForeignKey(x => x.AulaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<AlunoComentario>(e =>
            {
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                e.HasIndex(x => new { x.AlunoId, x.Visibilidade });
            });
        }
    }
}
