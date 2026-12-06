# VELOX

[English](README.md) · [简体中文](README.zh-CN.md) · **Português do Brasil**

**Orquestrador de recursos em tempo de execução para jogos no Windows.**

O Velox coordena posicionamento de CPU, threads críticas, prioridade de processos, política de energia e atividade em segundo plano durante uma partida. O objetivo é usar melhor o hardware que você já tem, com configurações por jogo e restauração ao sair.

**Versão do código-fonte 3.3.2.0 · Windows 10 2004+ / Windows 11 · GPL-3.0-only**

[Repositório](https://github.com/Xuanz1017/Velox) · [Lançamentos](https://github.com/Xuanz1017/Velox/releases) · [Issues](https://github.com/Xuanz1017/Velox/issues) · [Licença](LICENSE) · [Aviso](NOTICE)

## Sobre o projeto

Este repositório contém o código-fonte do cliente Velox, os scripts de compilação e os testes de regressão executáveis. O cliente Windows é compilado a partir desta árvore de código. Informações de download e lançamento ficam na [página de lançamentos](https://github.com/Xuanz1017/Velox/releases).

O Velox é uma distribuição modificada de um projeto de código aberto licenciado sob GPL-3.0-only. Os avisos de copyright, o texto da licença e os créditos originais são mantidos em [NOTICE](NOTICE) e [LICENSE](LICENSE). As modificações e a marca atual são mantidas por Xx.

## O que ele faz

Durante uma partida, o Velox pode:

- Reduzir a competição de processos em segundo plano elegíveis.
- Coordenar posicionamento de threads, afinidade de CPU e prioridade do jogo.
- Gerenciar a política de energia e o comportamento do timer do jogo ativo.
- Aplicar perfis por jogo e verificar se as configurações entraram em vigor.
- Restaurar alterações quando o jogo termina e tentar recuperar após um encerramento inesperado.
- Exportar registros de diagnóstico para solução de problemas.

A disponibilidade depende da versão do Windows, hardware, drivers e jogo. Algumas operações exigem privilégios de administrador.

## Compilar a partir do código-fonte

Requisitos:

- Windows 10 2004 ou posterior, x64.
- Compilador C# do .NET Framework e Windows PowerShell incluídos no Windows.
- Visual Studio Build Tools com ferramentas MSVC x64 e um Windows SDK (`link.exe`, `lib.exe`, `rc.exe`).

O script localiza as ferramentas com `vswhere`; o `build.cmd` também mantém um gancho por variável de ambiente para apontar para um script de toolchain próprio.

```bat
build.cmd -b prod
```

O resultado é `build\Velox.exe`. Ele importa apenas KERNEL32 e mscoree e não exige runtime VC. A compilação verifica a implementação e a identidade da versão.

Para gerar uma cópia IL pura de teste:

```bat
build.cmd -b dev build\Velox.selftest.exe --il-only
```

## Testes

Execute as suítes públicas de regressão com:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Run-PublicTests.ps1
```

Os testes usam configurações em memória, interfaces controladas ou processos isolados. As janelas de teste ficam ocultas e não iniciam o ponto de entrada normal do aplicativo.

## Estrutura

- `src/` — código-fonte do cliente.
- `build.cmd` — entrada de compilação de produção e de teste.
- `tools/` — scripts de compilação, teste e validação.
- `tests/` — testes de regressão.
- `docs/` — guia do código-fonte e notas de desenvolvimento.

## Licença

O Velox é distribuído sob **GPL-3.0-only**. Consulte [LICENSE](LICENSE) para o texto completo e [NOTICE](NOTICE) para copyright e créditos.

Relatos de problemas e discussões construtivas são bem-vindos em [GitHub Issues](https://github.com/Xuanz1017/Velox/issues).
