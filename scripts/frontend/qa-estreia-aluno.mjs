// Prova o lado do ALUNO da regra de estreia (RN25):
//  - cria aluno + matricula na turma do curso CRI005;
//  - aula agendada (futura) NAO aparece para o aluno e concluir da 401;
//  - aula imediata aparece.
// Roda depois do qa-curso-estreia.mjs (usa o curso "Curso CRI005 *" mais novo).
export default async function run(page) {
  await page.goto('http://localhost:4300/login');

  return await page.evaluate(async () => {
    const H = { 'Content-Type': 'application/json' };
    const login = await (await fetch('/api/auth/login', {
      method: 'POST', headers: H,
      body: JSON.stringify({ email: 'admin@classroom.local', senha: 'ClassRoom-Admin-2026!' })
    })).json();
    const A = { ...H, Authorization: 'Bearer ' + login.token };

    const projetos = await (await fetch('/api/projetos', { headers: A })).json();
    const curso = projetos.filter((p) => p.nome.startsWith('Curso CRI005')).pop();
    if (!curso) return { erro: 'curso CRI005 nao encontrado' };

    let classes = await (await fetch('/api/classes?projetoId=' + curso.id, { headers: A })).json();
    const classeId = classes[0].id;

    // Aluno novo (email unico).
    const email = 'aluno' + Date.now() + '@qa.local';
    const senha = 'Aluno@123456';
    const criarAluno = await fetch('/api/usuarios', {
      method: 'POST', headers: A,
      body: JSON.stringify({
        nome: 'Aluno QA Estreia', email, senha, perfil: 'ALUNO',
        projetoIds: [curso.id], telefone: '5511999990000'
      })
    });
    const aluno = await criarAluno.json();
    if (!criarAluno.ok) return { erroCriarAluno: criarAluno.status, detalhe: aluno };

    // Matricula na turma.
    await fetch('/api/classes/' + classeId + '/matriculas', {
      method: 'POST', headers: A,
      body: JSON.stringify({ alunoId: aluno.id })
    });

    // Login como aluno.
    const alunoLogin = await (await fetch('/api/auth/login', {
      method: 'POST', headers: H,
      body: JSON.stringify({ email, senha })
    })).json();
    const AL = { ...H, Authorization: 'Bearer ' + alunoLogin.token };

    // Aulas visiveis para o aluno.
    const aulas = await (await fetch('/api/aulas?classeId=' + classeId, { headers: AL })).json();
    const titulos = aulas.map((a) => a.titulo);
    const agendada = aulas.find((a) => a.titulo.startsWith('Aula agendada'));
    const imediata = aulas.find((a) => a.titulo.startsWith('Aula imediata'));

    // O aluno ve a IMEDIATA, nao a AGENDADA.
    const resultado = {
      alunoCriado: aluno.id,
      veImediata: !!imediata,
      veAgendada: !!agendada,
      totalAulasAluno: aulas.length,
    };

    // Detalhe e concluir da aula agendada devem falhar (404 / 401).
    // Descobre o id da agendada pelo admin (o aluno nao a enxerga).
    const aulasAdmin = await (await fetch('/api/aulas?classeId=' + classeId, { headers: A })).json();
    const agendadaAdmin = aulasAdmin.find((a) => a.titulo.startsWith('Aula agendada'));
    if (agendadaAdmin) {
      const det = await fetch('/api/aulas/' + agendadaAdmin.id, { headers: AL });
      const concl = await fetch('/api/aulas/' + agendadaAdmin.id + '/concluir', { method: 'POST', headers: AL, body: '{}' });
      resultado.detalheAgendadaStatus = det.status;   // espera 404
      resultado.concluirAgendadaStatus = concl.status; // espera 401
    }

    return resultado;
  });
}
