# Spec 000 · Reglas de dependencia del monolito modular

- **Estado:** Implementada
- **Módulos afectados:** todos
- **Tests:** `tests/FleetFlow.ArchitectureTests/ModuleBoundaryTests.cs`

## Contexto

FleetFlow es un monolito modular con cinco módulos: Tenants, Fleet, Routes, Billing y Notifications.
Cada módulo tiene dos proyectos:

- `FleetFlow.Modules.X`: implementación (dominio, casos de uso, persistencia, endpoints). Es privada del módulo.
- `FleetFlow.Modules.X.Contracts`: API pública del módulo (DTOs, eventos de integración, interfaces).

Si un módulo usa las clases internas de otro, el monolito se convierte en una bola de barro y deja de ser posible
extraer un módulo a un servicio aparte. La regla tiene que comprobarse automáticamente en cada build, no en las revisiones.

## Criterios de aceptación

**CA-1. Un módulo no depende de la implementación de otro módulo**
- Dado el ensamblado de implementación de un módulo A
- Cuando alguno de sus tipos usa un tipo del ensamblado de implementación de otro módulo B
- Entonces el test de arquitectura falla e indica el tipo infractor

**CA-2. Un módulo sí puede depender de los Contracts de otro módulo**
- Dado el módulo A que usa un tipo de `FleetFlow.Modules.B.Contracts`
- Cuando se ejecutan los tests de arquitectura
- Entonces pasan

**CA-3. Los Contracts no dependen de ninguna implementación**
- Dado el ensamblado `.Contracts` de cualquier módulo
- Cuando alguno de sus tipos usa un tipo de un ensamblado de implementación (propio o ajeno)
- Entonces el test de arquitectura falla

**CA-4. El SharedKernel no depende de ningún módulo**
- Dado el ensamblado `FleetFlow.SharedKernel`
- Cuando alguno de sus tipos usa un tipo de cualquier módulo (implementación o contratos)
- Entonces el test de arquitectura falla

**CA-5. Ningún proyecto de módulo referencia el ensamblado de implementación de otro módulo**
- Dado el ensamblado de implementación de un módulo A
- Cuando entre sus referencias aparece el ensamblado de implementación de otro módulo B
- Entonces el test de arquitectura falla

## Fuera de alcance

- Reglas de capas dentro de cada módulo (Domain / Application / Infrastructure): se añadirán cuando los módulos tengan código.
- Comunicación asíncrona entre módulos (Outbox): spec propia en la fase 3.
