# PC Turbo

Programa para Windows 10 e 11 que analisa o PC, mostra as peças em 3D, limpa o que sobra e ajuda a otimizar jogos.

**[Baixar a versão mais recente](https://github.com/Tiosamx1/PCturbo/releases/latest/download/PCTurbo.exe)**

- Painel com uso e temperaturas em tempo real
- Otimização por jogo, com opção atual e ideal
- Limpeza, Lixeira, programas e arquivos parados, sempre com confirmação antes de apagar
- Teste de internet: ping, variação, perda, download e upload, com explicação do resultado
- PC em 3D com as suas peças: busca pelo nome, mostra as opções e veste o modelo com a foto da peça (as fotos ficam só no seu PC)
- Limpeza de cache, histórico, cookies e abas salvas dos navegadores, sem tocar nas senhas
- Sugestão de upgrades pelo seu orçamento, com preços do dia em várias lojas
- Ajustes do Windows que podem ser desfeitos
- Aviso dentro do app quando sai uma versão nova

O programa pede permissão de administrador. Como ele não tem assinatura digital paga, o Windows pode mostrar um aviso na primeira vez que for aberto.

## Compilar

Não precisa instalar nada: `compilar.ps1` usa o compilador que já vem no Windows.

## Publicar uma versão

1. Aumente o número em `src/Programa.cs` (`AssemblyVersion`).
2. Envie o código com `git push`.
3. Rode `publicar.ps1 -Notas "O que mudou"`.
