// Semeia atividade REAL para o dashboard: procura um projeto que tenha turma,
// cria uma aula PASSADA, um aluno matriculado, e faz o aluno concluir + avaliar.
export default async function run(page) {
  await page.goto('http://localhost:4300/login');
  return await page.evaluate(async () => {
    const H = { 'Content-Type': 'application/json' };
    const login = await (await fetch('/api/auth/login', { method: 'POST', headers: H,
      body: JSON.stringify({ email: 'admin@classroom.local', senha: 'ClassRoom-Admin-2026!' }) })).json();
    const A = { ...H, Authorization: 'Bearer ' + login.token };

    const projetos = await (await fetch('/api/projetos', { headers: A })).json();
    let projeto = null, classe = null;
    for (const p of projetos) {
      const classes = await (await fetch('/api/classes?projetoId=' + p.id, { headers: A })).json();
      if (classes.length) { projeto = p; classe = classes[0]; break; }
    }
    if (!classe) return { erro: 'nenhum projeto com turma' };

    const ontem = new Date(Date.now() - 864e5).toISOString().slice(0, 10);
    const aula = await (await fetch('/api/aulas', { method: 'POST', headers: A, body: JSON.stringify({
      classeId: classe.id, titulo: 'Aula concluida (QA dashboard)', conteudo: 'Aula passada com progresso',
      dataAula: ontem, estreiaImediata: true, materiais: [],
    }) })).json();
    if (!aula.id) return { erroAula: aula };

    const email = 'alunodash' + Date.now() + '@qa.local';
    const aluno = await (await fetch('/api/usuarios', { method: 'POST', headers: A, body: JSON.stringify({
      nome: 'Aluno Dashboard', email, senha: 'Aluno@123456', perfil: 'ALUNO',
      projetoIds: [projeto.id], telefone: '5511999991234',
    }) })).json();
    await fetch('/api/classes/' + classe.id + '/matriculas', { method: 'POST', headers: A,
      body: JSON.stringify({ alunoId: aluno.id }) });

    const al = await (await fetch('/api/auth/login', { method: 'POST', headers: H,
      body: JSON.stringify({ email, senha: 'Aluno@123456' }) })).json();
    const AL = { ...H, Authorization: 'Bearer ' + al.token };
    const c1 = await fetch('/api/aulas/' + aula.id + '/concluir', { method: 'POST', headers: AL, body: '{}' });
    const c2 = await fetch('/api/aulas/' + aula.id + '/avaliar', { method: 'PUT', headers: AL, body: JSON.stringify({ nota: 5 }) });

    return { projeto: projeto.nome, classe: classe.nome, aulaId: aula.id, aluno: email,
             concluir: c1.status, avaliar: c2.status };
  });
}
