#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Services;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Historia "video dentro da plataforma" (CRI-009).
    ///
    /// A decisao de COMO reproduzir mora no dominio (<see cref="MaterialVideoResolver"/>)
    /// e viaja pronta no MaterialDto.Video; o front so escolhe o player. O
    /// risco aqui e o contrato divergir do que o aluno tem cadastrado: link do
    /// YouTube, arquivo enviado, link de outro site ou material incompleto.
    /// </summary>
    public sealed class MaterialVideoTests
    {
        [Theory]
        [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://youtu.be/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ?rel=0")]
        [InlineData("https://youtube.com/shorts/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ")]
        public void Link_do_youtube_vira_embed_com_o_id(string url)
        {
            var v = MaterialVideoResolver.Resolver(TipoMaterial.Youtube, null, url);

            Assert.NotNull(v);
            Assert.Equal(VideoFonte.Youtube, v!.Fonte);
            Assert.Equal("dQw4w9WgXcQ", v.YouTubeId);
            Assert.Null(v.Url);      // quem monta a URL do iframe e o front
        }

        [Fact]
        public void Arquivo_de_video_enviado_vira_player_do_arquivo()
        {
            var fileId = Guid.NewGuid();
            var v = MaterialVideoResolver.Resolver(TipoMaterial.Video, fileId, null);

            Assert.NotNull(v);
            Assert.Equal(VideoFonte.Arquivo, v!.Fonte);
            Assert.Null(v.YouTubeId);
            // A URL e derivada do FileId pelo cliente (mesmo caminho da foto/PDF).
        }

        [Fact]
        public void Link_do_youtube_colado_como_Video_ainda_toca_embutido()
        {
            // O usuario escolhe "Video" e cola um link do YouTube: o embed ganha
            // do "arquivo ausente" -- senao abriria uma pagina externa sem motivo.
            var v = MaterialVideoResolver.Resolver(TipoMaterial.Video, null, "https://youtu.be/abcdefghijk");

            Assert.Equal(VideoFonte.Youtube, v!.Fonte);
            Assert.Equal("abcdefghijk", v.YouTubeId);
        }

        [Fact]
        public void Link_de_outro_site_vira_link_externo()
        {
            var v = MaterialVideoResolver.Resolver(TipoMaterial.Video, null, "https://vimeo.com/123456");

            Assert.Equal(VideoFonte.Link, v!.Fonte);
            Assert.Equal("https://vimeo.com/123456", v.Url);
            Assert.Null(v.YouTubeId);
        }

        [Theory]
        [InlineData("https://cdn.exemplo.com/aula.mp4")]
        [InlineData("https://cdn.exemplo.com/aula.mp4?token=abc")]
        [InlineData("/qa-video.mp4")]
        [InlineData("https://cdn.exemplo.com/aula.WEBM")]
        [InlineData("https://cdn.exemplo.com/aula.mov")]
        public void Link_direto_de_arquivo_de_video_vira_player(string url)
        {
            // Defeito pego no E2E: um MP4 tratado como "pagina externa" mandava o
            // aluno para outro aba em vez de tocar no player da aula.
            var v = MaterialVideoResolver.Resolver(TipoMaterial.Video, null, url);

            Assert.Equal(VideoFonte.Arquivo, v!.Fonte);
            Assert.Null(v.Url);
        }

        [Fact]
        public void Pagina_html_continua_link_externo()
        {
            Assert.False(MaterialVideoResolver.EhArquivoDeVideo("https://exemplo.com/aula.html"));
            Assert.False(MaterialVideoResolver.EhArquivoDeVideo("https://exemplo.com/assistir"));
            Assert.True(MaterialVideoResolver.EhArquivoDeVideo("https://exemplo.com/v.mp4"));
        }

        [Fact]
        public void Video_sem_arquivo_e_sem_link_e_desconhecido()
        {
            var v = MaterialVideoResolver.Resolver(TipoMaterial.Video, null, "   ");

            Assert.Equal(VideoFonte.Desconhecido, v!.Fonte);
        }

        [Theory]
        [InlineData(TipoMaterial.Imagem)]
        [InlineData(TipoMaterial.Pdf)]
        [InlineData(TipoMaterial.Link)]
        public void Material_que_nao_e_video_nao_tem_reproducao(TipoMaterial tipo)
        {
            Assert.Null(MaterialVideoResolver.Resolver(tipo, Guid.NewGuid(), null));
            Assert.Null(MaterialVideoResolver.Resolver(tipo, null, "https://exemplo.com"));
        }

        [Fact]
        public void Arquivo_de_video_ganha_do_link_externo_quando_os_dois_existem()
        {
            // A invariante do material (ArquivoFileId XOR UrlExterna) deveria
            // impedir os dois; se chegar assim, o arquivo (que e nosso) ganha.
            var v = MaterialVideoResolver.Resolver(TipoMaterial.Video, Guid.NewGuid(), "https://vimeo.com/1");
            Assert.Equal(VideoFonte.Arquivo, v!.Fonte);
        }

        [Fact]
        public void Dto_de_video_descreve_o_contrato_que_o_front_recebe()
        {
            var dto = new VideoReproducaoDto { Fonte = VideoFonte.Youtube, VideoYoutubeId = "dQw4w9WgXcQ" };
            Assert.Equal(VideoFonte.Youtube, dto.Fonte);
            Assert.Equal("dQw4w9WgXcQ", dto.VideoYoutubeId);
            Assert.Null(dto.Url);
        }
    }
}
