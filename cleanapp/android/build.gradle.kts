allprojects {
    repositories {
        google()
        mavenCentral()
    }
}

subprojects {
    project.evaluationDependsOn(":app")
    project.layout.buildDirectory.set(
        rootProject.layout.projectDirectory.dir("../build/${project.name}")
    )
}

rootProject.layout.buildDirectory.set(
    rootProject.layout.projectDirectory.dir("../build")
)

tasks.register<Delete>("clean") {
    delete(rootProject.layout.buildDirectory)
}
